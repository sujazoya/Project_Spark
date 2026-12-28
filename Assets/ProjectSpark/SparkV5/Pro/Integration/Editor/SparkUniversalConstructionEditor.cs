using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    [InitializeOnLoad]
    internal sealed partial class SparkUniversalConstructionEditor : IPreprocessBuildWithReport
    {
        private const string Menu = "Project Spark/SUPER AI/Universal Auto Draw/";
        private const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        private const string Reports = "Reports/SuperAI_v19";
        private const string Request = "Logs/SuperAI_v19/editor.request";
        private const string AuditV21Request = "Logs/SuperAI_v21/audit.request";
        private const string AuditV21Evidence = "Reports/SuperAI_v21/Evidence";

        static SparkUniversalConstructionEditor() => EditorApplication.update += Poll;
        public int callbackOrder => 0;

        [MenuItem(Menu + "Audit v20 Construction Evidence")]
        private static void AuditV20() => AuditEvidence("Reports/SuperAI_v20", true);

        [MenuItem(Menu + "Audit v21 Construction Evidence")]
        private static void AuditV21() => AuditEvidence(AuditV21Evidence, false);

        private static void AuditEvidence(string folder, bool publishPreview) => WithCampaign(manager =>
        {
            var entries = new List<SparkConstructionEvidence.Entry>();
            var plans = Plans();
            foreach (int index in manager.GetCampaignLevelIndices())
            {
                var level = manager.GetLevel(index);
                if (!level) continue;
                var entry = new SparkConstructionEvidence.Entry { level = level.LevelNumber };
                entries.Add(entry);
                try
                {
                    var layout = manager.LayoutLoader.GetAuthoredPrefab(level);
                    if (!layout || layout.LevelDefinition != level)
                    { entry.blocker = "Missing authored layout or matching level definition."; continue; }
                    entry.layout = layout.name;
                    if (!level.Validate(out string problem) || !layout.SceneBindings || !layout.SceneBindings.Validate(out problem))
                    { entry.blocker = string.IsNullOrEmpty(problem) ? "Missing layout-owned binding table." : problem; continue; }

                    var matching = plans.Where(plan => plan.IsApproved && plan.LevelNumber == level.LevelNumber &&
                        plan.LayoutName == layout.name).ToArray();
                    if (matching.Length > 1)
                    { entry.blocker = "Multiple approved assets match this layout."; continue; }
                    var approved = matching.SingleOrDefault();
                    SparkNativeWiringPlan.WireStep[] steps;
                    if (approved)
                    {
                        entry.evidence = approved.SchematicReference;
                        steps = approved.Wires.ToArray();
                    }
                    else if (!TryReadMissionWires(level, layout, out steps, out entry.evidence, out problem))
                    { entry.blocker = problem; continue; }

                    var draft = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                    try
                    {
                        draft.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                            { levelNumber = level.LevelNumber, layoutName = layout.name, wires = steps });
                        problem = ValidateSteps(draft, layout);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(draft); }
                    if (!string.IsNullOrEmpty(problem)) { entry.blocker = problem; continue; }

                    entry.revision = SparkNativeWiringPlan.AuthoredRevision(level, layout, entry.evidence);
                    entry.runtimeEndpoints = steps.SelectMany(step => new[] { step.fromId, step.toId }).Distinct()
                        .Where(id => !layout.SceneBindings.TryGetTerminal(id, out _)).OrderBy(id => id).ToArray();
                    entry.wires = steps;
                    if (approved && (!approved.MatchesReviewedLayout(level, layout, out problem) ||
                        !approved.ValidateStoredAuthoredRevision(out problem)))
                        entry.blocker = problem ?? "Approved revision differs from current authored evidence.";
                }
                catch (Exception failure) { entry.blocker = failure.Message; }
            }

            var report = new SparkConstructionEvidence.Campaign { levels = entries.OrderBy(entry => entry.level).ToArray() };
            Directory.CreateDirectory(folder);
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(Path.Combine(folder, "ConstructionEvidence.json"), json);
            const string runtime = "Assets/Resources/SparkConstructionEvidenceV20.json";
            if (publishPreview && (!File.Exists(runtime) || File.ReadAllText(runtime) != json))
            {
                File.WriteAllText(runtime, json);
                AssetDatabase.ImportAsset(runtime);
            }
            Debug.Log($"SUPER AI audited {entries.Count} campaign entries; {entries.Count(entry => entry.wires?.Length > 0 && string.IsNullOrEmpty(entry.blocker))} passed authored wiring structure checks. Evidence: {folder}");
        });

        [MenuItem(Menu + "Scan All 130 Levels")]
        [MenuItem(Menu + "Validate All Plans")]
        [MenuItem(Menu + "Export Campaign Report")]
        private static void Export() => WithCampaign(manager => Scan(manager, false));

        [MenuItem(Menu + "Generate Construction Plan Drafts")]
        private static void Generate() => WithCampaign(manager => Scan(manager, true));

        [MenuItem(Menu + "Import Generated Mission Draft")]
        private static void ImportMissionDraft()
        {
            string path = EditorUtility.OpenFilePanel("Select a generated mission wiring draft",
                Path.Combine(Reports, "Drafts"), "json");
            if (string.IsNullOrEmpty(path)) return;
            var draft = JsonUtility.FromJson<SparkNativeWiringPlan.RecordedDraft>(File.ReadAllText(path));
            if (draft == null || draft.schemaVersion != 1 ||
                draft.wires == null && draft.boardProcedure == SparkNativeWiringPlan.BoardProcedure.None) return;
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, draft.levelNumber, out var definition, out var layout) || layout.name != draft.layoutName ||
                    !layout.SceneBindings)
                { Debug.LogWarning("The draft does not match a unique authored level layout."); return; }
                string source;
                if (draft.workstationProcedure)
                {
                    if (!SparkWorkstationVerification.TryRead(definition, layout, out source, out string error))
                    { Debug.LogWarning(error); return; }
                }
                else if (draft.boardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
                {
                    if (!TryReadBoardProcedure(definition, layout, draft.boardProcedure, out source, out string error))
                    { Debug.LogWarning(error); return; }
                }
                else
                {
                    if (!TryReadMissionWires(definition, layout, out var current, out source, out string error))
                    { Debug.LogWarning(error); return; }
                    if (draft.wires.Length != current.Length || !current.Zip(draft.wires, (a, b) =>
                        b != null && a.fromId == b.fromId && a.toId == b.toId).All(match => match))
                    { Debug.LogWarning("Generate the draft again using the current authored wiring requirements."); return; }
                }
                var plan = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                plan.LoadDraft(draft);
                string problem = ValidateSteps(plan, layout);
                if (problem != null)
                { UnityEngine.Object.DestroyImmediate(plan); Debug.LogWarning(problem); return; }
                if (plan.RegistrationControls.Count > 0 || plan.Replacement != null || plan.WorkstationProcedure ||
                    plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None || !string.IsNullOrEmpty(plan.CompletionSupplyId))
                {
                    var serializedPlan = new SerializedObject(plan);
                    serializedPlan.FindProperty("schematicReference").stringValue = source;
                    serializedPlan.ApplyModifiedPropertiesWithoutUndo();
                }
                const string folder = "Assets/Resources/SparkNativeWirePlans";
                string output = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Level_{draft.levelNumber:000}_MissionDraft.asset");
                AssetDatabase.CreateAsset(plan, output);
                Selection.activeObject = plan;
                Debug.Log($"Imported unapproved mission draft {output}. Schematic evidence for explicit review: {source}");
            });
        }

        [MenuItem(Menu + "Review Selected Plan")]
        private static void Review()
        {
            if (!(Selection.activeObject is SparkNativeWiringPlan plan))
            { Debug.LogWarning("Select a native wiring plan asset to review."); return; }
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, plan.LevelNumber, out var level, out var layout))
                { Debug.LogWarning("The selected plan has no unique campaign level and authored layout."); return; }
                Debug.Log($"Level {level.LevelNumber} / {layout.name}\nEvidence: {plan.SchematicReference}\n" +
                    string.Join("\n", plan.Wires.Select((s, i) => $"{i + 1}. {s?.fromId} → {s?.toId}")) +
                    (plan.RegistrationControls.Count > 0 ? "\nMachine: " + string.Join(", ", plan.RegistrationControls) : "") +
                    (plan.Replacement is { } part
                        ? $"\nReplacement: isolate {part.supplyId}, seat {part.resistanceOhms} Ω at {part.slotId}, verify {part.inputId} and {part.outputId}, wire, close {part.switchId}, then energize."
                        : "") +
                    (!string.IsNullOrEmpty(plan.CompletionSupplyId)
                        ? $"\nPower supply: {plan.CompletionSupplyId}. " +
                            (plan.IsolateSupplyBeforeWiring ? "Isolate the reviewed output before wiring. " : "Require a pre-isolated bench. ") +
                            "Activate only after the exact native connections and isolated electrical evaluation verify."
                        : "") +
                    (plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None
                        ? "\nDigital Nexus isolated assembly: 70 panel fits and solders, 20 panel vias, original-hand W001–W092 and W093." : "") +
                    (plan.NativeBoardProcedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning
                        ? "\nNative powered commissioning: approved firmware, boot, bus diagnosis, three fault trials and W093 safety recovery." : "") +
                    "\n" + ValidateSteps(plan, layout));
            });
        }

        [MenuItem(Menu + "Approve Selected Registration Procedure")]
        private static void ApproveRegistrationProcedure()
        {
            if (!(Selection.activeObject is SparkNativeWiringPlan plan) || plan.RegistrationControls.Count == 0) return;
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, 48, out var definition, out var layout) || plan.LevelNumber != 48 ||
                    plan.LayoutName != layout.name)
                { Debug.LogWarning("Select a draft for the active authored Level 48 registration layout."); return; }
                string problem = ValidateSteps(plan, layout);
                if (problem != null) { Debug.LogWarning(problem); return; }
                if (string.IsNullOrWhiteSpace(plan.Reviewer))
                { Debug.LogWarning("Enter the accountable reviewer in the selected plan's Reviewed By field."); return; }
                if (!TryReadMissionWires(definition, layout, out var steps, out string source, out problem) ||
                    steps.Length != plan.Wires.Count ||
                    !steps.Zip(plan.Wires, (a, b) => a.fromId == b.fromId && a.toId == b.toId).All(match => match))
                { Debug.LogWarning(problem ?? "The draft's wires differ from the native registration order."); return; }
                if (Plans().Any(other => other != plan && other.IsApproved && other.LevelNumber == 48 && other.LayoutName == layout.name))
                { Debug.LogWarning("Resolve the existing matching production approval before adding a new one."); return; }

                string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, source);
                string evidencePath = Path.Combine(AuditV21Evidence, "v212-level48-safe.txt");
                if (!File.Exists(evidencePath))
                { Debug.LogWarning("A passing autonomous Level 48 review log is required."); return; }
                string evidence = File.ReadAllText(evidencePath);
                if (!evidence.Contains($"PASS Level 48 autonomous native wiring and machine operation at 6/6. Review revision {revision}.", StringComparison.Ordinal) ||
                    !evidence.Contains("PASS Level 48 wire 7 original-hand contact while grounded.", StringComparison.Ordinal) ||
                    !evidence.Contains("PASS Level 48 safe original-hand retraction with zero table penetrations and native grip released.", StringComparison.Ordinal) ||
                    !evidence.Contains("PASS Verification complete.", StringComparison.Ordinal) ||
                    !evidence.Contains("Returned to Edit Mode.", StringComparison.Ordinal) ||
                    evidence.Contains("FAIL ", StringComparison.Ordinal))
                { Debug.LogWarning("The current authored revision has no passing autonomous registration evidence."); return; }
                if (!EditorUtility.DisplayDialog("Approve Level 48 production automation",
                    $"Reviewer: {plan.Reviewer}\n{plan.Wires.Count} native wires and {plan.RegistrationControls.Count} ordered machine controls.\n" +
                    $"Evidence: {evidencePath}\nRevision: {revision}\nAuthorize this procedure for production Auto Draw?",
                    "Approve reviewed procedure", "Cancel")) return;
                Undo.RecordObject(plan, "Approve reviewed Level 48 registration procedure");
                if (!plan.TryApprove(plan.Reviewer, source, out problem) ||
                    !plan.ReviewAuthoredRevision(definition, layout, out problem))
                { Debug.LogWarning(problem); return; }
                EditorUtility.SetDirty(plan);
                AssetDatabase.SaveAssetIfDirty(plan);
            });
        }

        [MenuItem(Menu + "Approve Selected Reviewed Revision")]
        private static void ApproveRevision()
        {
            if (!(Selection.activeObject is SparkNativeWiringPlan plan)) return;
            if (plan.LevelNumber is >= 11 and <= 15 or 48 || plan.WorkstationProcedure ||
                plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
            {
                Debug.LogWarning("Use the matching production procedure approval for this level's complete native action sequence.");
                return;
            }
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, plan.LevelNumber, out var level, out var layout))
                { Debug.LogWarning("The selected plan has no unique campaign level and authored layout."); return; }
                string problem = ValidateSteps(plan, layout);
                if (problem != null) { Debug.LogWarning(problem); return; }
                if (EditorUtility.DisplayDialog("Approve authored revision", $"Bind the existing review by {plan.Reviewer} " +
                    $"to Level {level.LevelNumber} and its current authored revision?\nEvidence: {plan.SchematicReference}",
                    "Bind reviewed revision", "Cancel"))
                    BindRevision(plan, level, layout);
            });
        }

        [MenuItem(Menu + "Approve Selected Resistor Procedure")]
        private static void ApproveReplacementProcedure()
        {
            if (!(Selection.activeObject is SparkNativeWiringPlan plan) || plan.Replacement == null) return;
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, plan.LevelNumber, out var definition, out var layout) || plan.LayoutName != layout.name)
                { Debug.LogWarning("Select the matching authored replacement draft."); return; }
                string problem = ValidateSteps(plan, layout);
                if (problem != null || string.IsNullOrWhiteSpace(plan.Reviewer))
                { Debug.LogWarning(problem ?? "Enter the accountable reviewer in the selected plan's Reviewed By field."); return; }
                if (!TryReadMissionWires(definition, layout, out var wires, out string source, out problem) ||
                    wires.Length != plan.Wires.Count ||
                    !wires.Zip(plan.Wires, (a, b) => a.fromId == b.fromId && a.toId == b.toId).All(match => match))
                { Debug.LogWarning(problem ?? "The draft's wire order does not match the authored recipe."); return; }
                if (Plans().Any(other => other != plan && other.IsApproved && other.LevelNumber == plan.LevelNumber))
                { Debug.LogWarning("Resolve the existing matching production approval before adding a new one."); return; }
                string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, source);
                string path = Path.Combine(AuditV21Evidence, plan.LevelNumber == 11 ? "v214-auto11.txt" : $"v212-auto{plan.LevelNumber}.txt");
                string replay = File.Exists(path) ? File.ReadAllText(path) : "";
                if (string.IsNullOrEmpty(revision) ||
                    !replay.Contains($"PASS Level {plan.LevelNumber} single-command physical stock placement, {wires.Length}/{wires.Length} native wires, original-hand switch and virtual supply reached official {definition.TargetCount}/{definition.TargetCount}. Review revision {revision}.", StringComparison.Ordinal) ||
                    !replay.Contains("PASS Verification complete.", StringComparison.Ordinal) ||
                    !replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal) ||
                    replay.Contains("FAIL ", StringComparison.Ordinal))
                { Debug.LogWarning("The exact draft revision needs complete single-command native construction evidence."); return; }
                var part = plan.Replacement;
                if (!EditorUtility.DisplayDialog("Approve production resistor procedure",
                    $"Reviewer: {plan.Reviewer}\nStock: {part.resistanceOhms} Ω in {part.slotId}\n" +
                    $"Wire sequence: {wires.Length} links\nNative controls: {part.switchId}, {part.supplyId}\n" +
                    $"Evidence: {path}\nRevision: {revision}\nAuthorize this exact procedure for production Auto Draw?",
                    "Approve reviewed procedure", "Cancel")) return;
                Undo.RecordObject(plan, "Approve reviewed resistor procedure");
                if (!plan.TryApprove(plan.Reviewer, source, out problem) ||
                    !plan.ReviewAuthoredRevision(definition, layout, out problem))
                { Debug.LogWarning(problem); return; }
                EditorUtility.SetDirty(plan);
                AssetDatabase.SaveAssetIfDirty(plan);
            });
        }

        private static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating) return;
            if (File.Exists(AuditV21Request))
            {
                File.Delete(AuditV21Request);
                try { AuditV21(); }
                catch (Exception problem)
                {
                    Directory.CreateDirectory(AuditV21Evidence);
                    File.WriteAllText(Path.Combine(AuditV21Evidence, "ConstructionAuditFailure.txt"), problem.ToString());
                    Debug.LogException(problem);
                }
                return;
            }
            if (File.Exists("Logs/SuperAI_v20/audit.request"))
            {
                File.Delete("Logs/SuperAI_v20/audit.request");
                try { AuditV20(); }
                catch (Exception problem) { Debug.LogException(problem); }
                return;
            }
            if (!File.Exists(Request)) return;
            string mode = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            string proof = "Logs/SuperAI_v19/EditorValidation.txt";
            try
            {
                WithCampaign(manager =>
                {
                    if (mode == "retain-level20-review")
                    {
                        var reviewed = Plans().Single(plan => plan.LevelNumber == 20 && plan.IsApproved);
                        if (!TryFindLevel(manager, 20, out var definition, out var prefab))
                            throw new InvalidOperationException("Level 20 has no unique authored identity.");
                        string problem = ValidateSteps(reviewed, prefab);
                        if (problem != null) throw new InvalidOperationException(problem);
                        if (!reviewed.HasRevisionReview) BindRevision(reviewed, definition, prefab);
                    }
                    if (mode == "retain-starter-review")
                        StoreMissionReview(manager, 1, "StarterPlayMode.txt", "PASS Starter native wiring and evaluator 1/1.");
                    if (mode == "retain-level48-review")
                        throw new InvalidOperationException("Level 48 production approval requires the explicit registration procedure review.");
                    Scan(manager, true);
                });
                File.WriteAllText(proof, "PASS campaign audit and evidence export completed. " + DateTimeOffset.Now.ToString("O"));
            }
            catch (Exception error) { File.WriteAllText(proof, "FAIL " + error); Debug.LogException(error); }
        }

        private static void StoreMissionReview(LevelGamePlayManager manager, int levelNumber, string proof, string success)
        {
            if (!TryFindLevel(manager, levelNumber, out var definition, out var layout))
                throw new InvalidOperationException($"Level {levelNumber} has no unique authored layout.");
            if (!TryReadMissionWires(definition, layout, out var steps, out string evidence, out string error))
                throw new InvalidOperationException(error);
            string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, evidence);
            string run = File.ReadAllText(Path.Combine("Logs/SuperAI_v19", proof));
            if (!run.Contains($"{success} Review revision {revision}.", StringComparison.Ordinal) ||
                !run.Contains("PASS Verification complete.", StringComparison.Ordinal) || run.Contains("FAIL ", StringComparison.Ordinal))
                throw new InvalidOperationException($"Level {levelNumber}'s current layout has no passing native gameplay review.");
            if (Plans().Any(plan => plan.IsApproved && plan.LevelNumber == levelNumber && plan.LayoutName == layout.name))
                return;
            var planAsset = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            planAsset.LoadDraft(new SparkNativeWiringPlan.RecordedDraft { levelNumber = levelNumber, layoutName = layout.name, wires = steps });
            if (!planAsset.TryApprove("Codex source and native gameplay review", evidence, out error) ||
                !planAsset.ReviewAuthoredRevision(definition, layout, out error))
                throw new InvalidOperationException(error);
            const string folder = "Assets/Resources/SparkNativeWirePlans";
            AssetDatabase.CreateAsset(planAsset, AssetDatabase.GenerateUniqueAssetPath($"{folder}/Level_{levelNumber:000}_NativeWiring_Reviewed.asset"));
            AssetDatabase.SaveAssetIfDirty(planAsset);
        }

        private static void BindRevision(SparkNativeWiringPlan plan, SparkLevelDefinition definition, SparkLevelLayout layout)
        {
            Undo.RecordObject(plan, "Bind existing wiring review to authored layout revision");
            if (!plan.ReviewAuthoredRevision(definition, layout, out string error))
                throw new InvalidOperationException(error);
            EditorUtility.SetDirty(plan);
            AssetDatabase.SaveAssetIfDirty(plan);
        }

        internal static void WithCampaign(Action<LevelGamePlayManager> inspect)
        {
            var scene = SceneManager.GetSceneByPath(MainMenu);
            bool preview = !scene.IsValid() || !scene.isLoaded;
            if (preview) scene = EditorSceneManager.OpenPreviewScene(MainMenu);
            try
            {
                var manager = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<LevelGamePlayManager>(true)).Single();
                inspect(manager);
            }
            finally { if (preview) EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static SparkNativeWiringPlan[] Plans() =>
            Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans");

        private static bool TryFindLevel(LevelGamePlayManager manager, int number, out SparkLevelDefinition definition,
            out SparkLevelLayout layout)
        {
            var matches = manager.GetCampaignLevelIndices().Select(manager.GetLevel)
                .Where(level => level && level.LevelNumber == number).Distinct().ToArray();
            definition = matches.Length == 1 ? matches[0] : null;
            layout = definition && manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(definition) : null;
            return definition && layout && layout.LevelDefinition == definition;
        }

        private static string ValidateSteps(SparkNativeWiringPlan plan, SparkLevelLayout layout)
        {
            if (!plan.ValidateStructure(out string problem)) return problem;
            var bindings = layout.SceneBindings;
            if (!bindings || !bindings.Validate(out problem)) return problem ?? "Missing authored binding owner.";
            if (plan.WorkstationProcedure && !SparkWorkstationVerification.TryRead(layout.LevelDefinition, layout, out _, out problem))
                return problem;
            if (plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.None)
                return TryReadBoardProcedure(layout.LevelDefinition, layout, plan.NativeBoardProcedure,
                    out _, out problem) ? null : problem;
            if (plan.Replacement is { } replacement)
            {
                if (!TryReadReplacementAction(layout.LevelDefinition, layout, out var expected, out problem)) return problem;
                if (replacement.resistanceOhms != expected.resistanceOhms || replacement.slotId != expected.slotId ||
                    replacement.inputId != expected.inputId || replacement.outputId != expected.outputId ||
                    replacement.supplyId != expected.supplyId || replacement.switchId != expected.switchId ||
                    replacement.graspBand != expected.graspBand)
                    return "The resistor procedure differs from the authored workstation and live Play Mode review.";
            }
            foreach (var wire in plan.Wires)
            {
                if (!bindings.IsTerminalIdDeclared(wire.fromId) || !bindings.IsTerminalIdDeclared(wire.toId))
                    return $"Undeclared endpoint in {wire.fromId} → {wire.toId}.";
                if (bindings.TryGetTerminal(wire.fromId, out var a) && bindings.TryGetTerminal(wire.toId, out var b) &&
                    (!a || !b || !a.Owner || !b.Owner || a == b || a.SharesElectricalOwnerWith(b) ||
                     !a.transform.IsChildOf(layout.transform) || !b.transform.IsChildOf(layout.transform)))
                    return $"Invalid terminal ownership in {wire.fromId} → {wire.toId}.";
            }
            return null;
        }

        internal static bool TryReadDigitalNexusProcedure(SparkLevelDefinition definition, SparkLevelLayout layout,
            out string evidence, out string error,
            SparkNativeWiringPlan.BoardProcedure procedure = SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated)
        {
            evidence = null;
            error = "The isolated procedure requires the actual Digital Nexus board, parts, pads and vias.";
            if (!definition || definition.LevelNumber != 100 || !layout || layout.LevelDefinition != definition) return false;
            var board = layout.GetComponentInChildren<SparkLevel100Process>(true);
            if (!board || board.layout != layout || !board.bench ||
                board.parts?.Length != SparkLevel100Process.PartCount || board.routes?.Length != SparkLevel100Process.RouteCount ||
                board.parts.Any(part => part == null || string.IsNullOrWhiteSpace(part.label) ||
                    !part.footprint || !part.model || !part.contact) ||
                board.parts.Select(part => part.label).Distinct(StringComparer.Ordinal).Count() != board.parts.Length)
                return false;
            var routes = board.routes.Append(board.jumper).ToArray();
            if (routes.Any(route => route == null || !route.from || !route.to || route.from == route.to ||
                !route.from.transform.IsChildOf(layout.transform) || !route.to.transform.IsChildOf(layout.transform) ||
                route.layer is < 1 or > 4 || route.barrel && string.IsNullOrWhiteSpace(route.viaId)) ||
                !routes.Select(route => route.id).SequenceEqual(Enumerable.Range(1, SparkLevel100Process.RouteCount + 1)
                    .Select(index => $"W{index:D3}")) ||
                routes.Where(route => route.barrel).Select(route => route.viaId).Distinct(StringComparer.Ordinal).Count()
                    != SparkLevel100Process.ViaCount) return false;
            string path = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(board));
            if (string.IsNullOrEmpty(path)) return false;
            evidence = path + "#TryExecuteConstructionAction";
            if (procedure == SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning)
            {
                string folder = path.Substring(0, path.LastIndexOf('/') + 1);
                string hub = "Assets/ProjectSpark/SparkV5/Pro/Integration/SparkEngineeringControlHub";
                evidence += "|" + folder + "SparkLevel100Controller.cs#TogglePower" +
                    "|" + folder + "SparkLevel100Firmware.cs#VerifyReadback" +
                    "|" + folder + "SparkLevel100Controls.cs#BuildControls" +
                    "|" + hub + ".BoardAssembly.cs#RunIsolatedBoard" +
                    "|" + hub + ".DigitalNexus.cs#RunDigitalNexusCommissioning" +
                    "|Assets/ProjectSpark/SparkV5/Pro/Integration/SparkNativeWireCinematic.cs#RouteBoardCopper" +
                    "|Assets/ProjectSpark/SparkV5/Pro/Integration/SparkTelescopicArms.cs#ApplyPoseNow";
            }
            error = null;
            return true;
        }

        [MenuItem(Menu + "Approve Selected Digital Nexus Isolated Procedure")]
        private static void ApproveDigitalNexusProcedure()
        {
            if (Selection.activeObject is not SparkNativeWiringPlan plan ||
                plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated) return;
            ApproveDigitalNexus(plan, commissioning: false);
        }

        [MenuItem(Menu + "Approve Selected Digital Nexus Commissioning Procedure")]
        private static void ApproveDigitalNexusCommissioning()
        {
            if (Selection.activeObject is not SparkNativeWiringPlan plan ||
                plan.NativeBoardProcedure != SparkNativeWiringPlan.BoardProcedure.DigitalNexusCommissioning) return;
            ApproveDigitalNexus(plan, commissioning: true);
        }

        private static void ApproveDigitalNexus(SparkNativeWiringPlan plan, bool commissioning)
        {
            WithCampaign(manager =>
            {
                if (!TryFindLevel(manager, 100, out var definition, out var layout) || layout.name != plan.LayoutName) return;
                string problem = ValidateSteps(plan, layout);
                if (problem != null || string.IsNullOrWhiteSpace(plan.Reviewer))
                { Debug.LogWarning(problem ?? "Enter the accountable reviewer."); return; }
                if (Plans().Any(other => other != plan && other.IsApproved && other.LevelNumber == 100))
                { Debug.LogWarning("Resolve the existing production approval first."); return; }
                if (!TryReadDigitalNexusProcedure(definition, layout, out string source, out problem, plan.NativeBoardProcedure))
                { Debug.LogWarning(problem); return; }
                string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, source);
                string path = Path.Combine(AuditV21Evidence,
                    commissioning ? "v213-board100-commissioning.txt" : "v213-board100-auto.txt");
                string success = commissioning ?
                    $"PASS Level 100 approved test assembly and native commissioning: 93 original-hand connections and official 6/6. Review revision {revision}." :
                    $"PASS Level 100 approved test isolated procedure: 70 panel fits and solders, 20 panel vias, 92 original-hand copper routes and W093, official 2/6. Review revision {revision}.";
                string replay = File.Exists(path) ? File.ReadAllText(path) : "";
                if (string.IsNullOrEmpty(revision) ||
                    !replay.Contains(success, StringComparison.Ordinal) ||
                    !replay.Contains("PASS Verification complete.", StringComparison.Ordinal) ||
                    !replay.Contains("PASS Player board checkpoint presence and digest unchanged.", StringComparison.Ordinal) ||
                    !replay.Contains("Returned to Edit Mode.", StringComparison.Ordinal) ||
                    replay.Contains("FAIL ", StringComparison.Ordinal))
                { Debug.LogWarning("The exact authored revision needs a passing replay for this procedure."); return; }
                string scope = commissioning ? "isolated assembly and powered commissioning (6/6)" :
                    "isolated assembly and continuity (2/6)";
                if (!EditorUtility.DisplayDialog("Approve Digital Nexus automation",
                    $"Reviewer: {plan.Reviewer}\nScope: {scope}.\nEvidence: {path}\nRevision: {revision}",
                    "Approve reviewed procedure", "Cancel")) return;
                Undo.RecordObject(plan, "Approve reviewed Digital Nexus procedure");
                if (!plan.TryApprove(plan.Reviewer, source, out problem) ||
                    !plan.ReviewAuthoredRevision(definition, layout, out problem))
                { Debug.LogWarning(problem); return; }
                EditorUtility.SetDirty(plan);
                AssetDatabase.SaveAssetIfDirty(plan);
            });
        }

        internal static bool TryReadReplacementAction(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.ResistorReplacement action, out string error)
        {
            action = null;
            error = "Replacement recipe needs the authored resistor layout and native controls.";
            if (!definition || !layout || definition.LevelNumber < 11 || definition.LevelNumber > 15 ||
                !layout.SceneBindings ||
                !layout.SceneBindings.TryGetComponent("PowerSupply_01", out var source) || source is not SparkPowerSupply ||
                !layout.SceneBindings.TryGetComponent("Power_Switch", out var device) || device is not SparkSwitch control ||
                !control.TryGetComponent<SwitchLeverController>(out var lever) || lever.Switch != control)
                return false;
            if (!TryReadMissionWires(definition, layout, out _, out _, out error)) return false;
            string alias = definition.LevelNumber switch { 14 => "R_LIMIT", 15 => "R1", _ => "R2" };
            if (!ValidateReplacementSlot(layout, alias, out error)) return false;
            action = new SparkNativeWiringPlan.ResistorReplacement
            {
                slotId = "Register_Slot_2", inputId = alias + "_Input", outputId = alias + "_Output",
                supplyId = "PowerSupply_01", switchId = "Power_Switch", graspBand = "Strip3",
                resistanceOhms = definition.LevelNumber is 11 or 12 ? 220 : 330
            };
            return true;
        }

        private static bool TryReadReplacementNetwork(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets";
            error = "The authored replacement network no longer matches its definition or bindings.";
            bool loadedDivider = definition.LevelNumber == 13;
            string expected = loadedDivider ? "Build a loaded 5 V voltage divider: a fixed 220 ohm R1"
                : "Build a 5 V series-parallel network: fixed 330 ohm R1";
            string fixedResistor = loadedDivider ? "Resistor_220" : "Resistor_330";
            if (!definition.Description.StartsWith(expected, StringComparison.Ordinal) ||
                definition.SourceCount != 1 || definition.TargetCount != 4 ||
                !definition.Description.Contains(loadedDivider ? "R2 with 330 ohm" : "R2 with 220 ohm", StringComparison.Ordinal) ||
                !definition.Targets.Any(target => target.TargetComponentId == "R2_Component" &&
                    target.RequiredPositiveTerminalId == "R2_Input" && target.RequiredNegativeTerminalId == "R2_Output"))
                return false;

            if (!ValidateReplacementSlot(layout, "R2", out error)) return false;

            var source = definition.PowerSources[0];
            var pairs = new List<SparkNativeWiringPlan.WireStep>();
            void Add(string from, string to) => pairs.Add(new SparkNativeWiringPlan.WireStep { fromId = from, toId = to });
            Add(source.PositiveTerminalId, "SwitchInput");
            Add("SwitchOutput", fixedResistor + "_Input");
            if (loadedDivider)
            {
                Add(fixedResistor + "_Output", "R2_Input");
                Add(fixedResistor + "_Output", "Resistor_470_Input");
                Add("R2_Output", source.NegativeTerminalId);
            }
            else
            {
                Add("SwitchOutput", "R2_Input");
                Add("R2_Output", "Resistor_470_Input");
                Add(fixedResistor + "_Output", source.NegativeTerminalId);
            }
            Add("Resistor_470_Output", source.NegativeTerminalId);
            foreach (var pair in pairs)
                if (!layout.SceneBindings.IsTerminalIdDeclared(pair.fromId) || !layout.SceneBindings.IsTerminalIdDeclared(pair.toId))
                { error = $"The authored network endpoints are incomplete: {pair.fromId} → {pair.toId}."; return false; }
            steps = pairs.ToArray();
            error = null;
            return true;
        }

        private static bool TryReadDistributionRecipe(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            const string guide = "Game-Creations/Level Creations/Level-11/Level_11_Complete_Creation_Canvas.md";
            const string extractor = "Assets/ProjectSpark/SparkV5/Pro/Integration/Editor/SparkUniversalConstructionEditor.cs";
            bool hasGuide=File.Exists(guide);
            evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets" +
                (hasGuide ? "|" + guide + "#Exact physical wire checklist" :
                    "|" + extractor + "#TryReadDistributionRecipe");
            error = "The authored three-branch distribution targets, fixed resistor values and exact endpoints must agree.";
            if (!definition || !layout || layout.LevelDefinition != definition || !layout.SceneBindings ||
                definition.SourceCount != 1 || definition.TargetCount != 4 ||
                !definition.RequireClosedReturn || !definition.RejectShortCircuit || !definition.RejectTargetShort ||
                !definition.Description.Contains("three-branch parallel power network", StringComparison.Ordinal) ||
                !definition.Description.Contains("overloaded 100 ohm R2 with 220 ohm", StringComparison.Ordinal))
                return false;
            if (!ValidateReplacementSlot(layout, "R2", out error)) return false;

            var source = definition.PowerSources[0];
            var bindings = layout.SceneBindings;
            if (!Mathf.Approximately(source.NominalVoltage, 5f) ||
                !bindings.TryGetComponent(source.SourceName, out var supplyDevice) || supplyDevice is not SparkPowerSupply supply ||
                !Mathf.Approximately(supply.OutputVoltage, 5f) ||
                !bindings.TryGetComponent("Power_Switch", out var switchDevice) || switchDevice is not SparkSwitch control ||
                !bindings.TryGetTerminal(source.PositiveTerminalId, out var positive) || positive != supply.PositiveTerminal ||
                !bindings.TryGetTerminal(source.NegativeTerminalId, out var negative) || negative != supply.NegativeTerminal ||
                !bindings.TryGetTerminal("SwitchInput", out var si) || si != control.InputTerminal ||
                !bindings.TryGetTerminal("SwitchOutput", out var so) || so != control.OutputTerminal)
            {error = "The authored 5 V switched source binding differs."; return false;}

            bool FixedBranch(string stem, float ohms, out SparkResistor resistor)
            {
                resistor = null;
                if (!bindings.TryGetTerminal(stem + "_Input", out var a) ||
                    !bindings.TryGetTerminal(stem + "_Output", out var b) ||
                    !a || !b || a == b || a.Owner is not SparkResistor r || b.Owner != r ||
                    !Mathf.Approximately(r.ResistanceOhms, ohms) || r.IsBurned || r.MaximumPowerWatts < 25f / ohms ||
                    !((a == r.TerminalA && b == r.TerminalB) || (a == r.TerminalB && b == r.TerminalA))) return false;
                resistor = r; return true;
            }
            if (!FixedBranch("Resistor_330", 330f, out var r1) || !FixedBranch("Resistor_470", 470f, out var r3) || r1 == r3)
            {error = "The two fixed 330/470 ohm native branch resistors do not agree."; return false;}
            // Topology is explicit in the authored definition. Its total-current
            // limits independently corroborate the 330/220/470 parallel network.
            float r2Current = 5f/220f;
            float total = 5f/330f + r2Current + 5f/470f;
            bool Target(SparkLevelTarget t, SparkLevelTarget.TargetType type, string component, string a, string b)
                => t != null && !t.Inverted && t.Type == type && t.TargetComponentId == component &&
                    t.RequiredPositiveTerminalId == a && t.RequiredNegativeTerminalId == b;
            int conductor = definition.Targets.Count(t => t!=null && !t.Inverted &&
                t.Type==SparkLevelTarget.TargetType.ComponentConducting &&
                bindings.TryGetComponent(t.TargetComponentId,out var device) && device==r1 &&
                t.RequiredPositiveTerminalId=="Resistor_330_Input" && t.RequiredNegativeTerminalId=="Resistor_330_Output");
            int r2I = definition.Targets.Count(t=>Target(t,SparkLevelTarget.TargetType.CurrentRange,"R2_Component","R2_Input","R2_Output") &&
                t.UseMaximumCurrent && t.MinimumCurrent<=r2Current && r2Current<=t.MaximumCurrent);
            int r2V = definition.Targets.Count(t=>Target(t,SparkLevelTarget.TargetType.VoltageRange,"R2_Component","R2_Input","R2_Output") &&
                t.UseMaximumVoltage && t.MinimumVoltage<=5f && 5f<=t.MaximumVoltage);
            int sourceI = definition.Targets.Count(t=>Target(t,SparkLevelTarget.TargetType.CurrentRange,source.SourceName,
                source.PositiveTerminalId,source.NegativeTerminalId) && t.UseMaximumCurrent && t.MinimumCurrent<=total && total<=t.MaximumCurrent);
            if (conductor!=1 || r2I!=1 || r2V!=1 || sourceI!=1 || supply.CurrentLimit<total)
            {error="Native target ranges do not corroborate the authored parallel distribution network.";return false;}

            // Preserve the existing authored checklist; its parallel branches are
            // produced by the same loop, never inferred from spatial appearance.
            var points = new List<(string from,string to)>{(source.PositiveTerminalId,"SwitchInput")};
            foreach(string branch in new[]{"Resistor_330","R2","Resistor_470"}) points.Add(("SwitchOutput",branch+"_Input"));
            foreach(string branch in new[]{"Resistor_330","R2","Resistor_470"}) points.Add((branch+"_Output",source.NegativeTerminalId));
            if (!bindings.TryGetTerminal("LCD_Terminal_A",out var ma) || !bindings.TryGetTerminal("LCD_Terminal_B",out var mb) ||
                !ma || !mb || ma.Owner is not SparkLCDMeter meter || mb.Owner!=meter || ma!=meter.TerminalA || mb!=meter.TerminalB ||
                meter.IsInlineCurrentMode || meter.MeterResistanceOhms<1000f)
            {error="The authored distribution meter is not a safe high-impedance native device.";return false;}
            // With the exact original checklist available retain its two meter
            // connections. The source-only fallback does not invent meter leads:
            // the source prefab already has two native physical cables, whose
            // actual live contact state is checked by the runtime harness audit.
            if(hasGuide)
            {
                points.Add(("LCD_Terminal_A","R2_Input"));
                points.Add(("LCD_Terminal_B",source.NegativeTerminalId));
            }
            else if(layout.GetComponentsInChildren<SparkSingleWire>(true).Length!=2)
            {error="The authored distribution harness inventory differs; meter topology requires review.";return false;}
            foreach (var pair in points)
                if (!bindings.IsTerminalIdDeclared(pair.from) || !bindings.IsTerminalIdDeclared(pair.to))
                { error = $"The distribution endpoints are incomplete for {pair.from} → {pair.to}."; return false; }
            steps = points.Select(pair => new SparkNativeWiringPlan.WireStep { fromId = pair.from, toId = pair.to }).ToArray();
            error = null;
            return true;
        }

        private static bool ValidateReplacementSlot(SparkLevelLayout layout, string alias, out string error)
        {
            const string slotId = "Register_Slot_2";
            var slots = layout.GetComponentsInChildren<SparkShelfSlot>(true)
                .Where(slot => slot.Kind == SparkShelfSlotKind.Workstation && slot.SlotId == slotId).ToArray();
            var bridges = layout.GetComponentsInChildren<SparkLevelWorkstationBindingBridge>(true);
            error = $"{alias} needs one enabled binding bridge and a unique {slotId} workstation.";
            if (slots.Length != 1 || !slots[0].Anchor || bridges.Length != 1 || !bridges[0].enabled) return false;

            string component = alias + "_Component";
            string input = alias + "_Input";
            string output = alias + "_Output";
            var slot = slots[0];
            error = $"{slotId} must publish the resistor aliases {component}, {input}, and {output}.";
            if (slot.EnableSmartBinding)
            {
                if (!slot.HasValidSmartBindingIds || slot.RuntimeComponentId != component ||
                    slot.RuntimeTerminalAId != input || slot.RuntimeTerminalBId != output) return false;
            }
            else
            {
                var rules = new SerializedObject(bridges[0]).FindProperty("workstations");
                int matches = 0;
                for (int i = 0; i < rules.arraySize; i++)
                {
                    var rule = rules.GetArrayElementAtIndex(i);
                    if (rule.FindPropertyRelative("slotId").stringValue != slotId) continue;
                    if (rule.FindPropertyRelative("componentBindingId").stringValue != component ||
                        rule.FindPropertyRelative("inputTerminalBindingId").stringValue != input ||
                        rule.FindPropertyRelative("outputTerminalBindingId").stringValue != output ||
                        rule.FindPropertyRelative("electricalTypeName").stringValue != nameof(SparkResistor))
                        return false;
                    matches++;
                }
                if (matches != 1) return false;
            }
            error = null;
            return true;
        }

        private static bool TryReadParallelLedRecipe(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets";
            bool dualLed = definition.LevelNumber == 15;
            string alias = dualLed ? "R1" : "R_LIMIT";
            string start = dualLed ? "Build two independent LED branches in parallel from a switched 5 V supply"
                : "Build a 5 V parallel circuit. Branch A has a replaceable resistor";
            error = "The current definition differs from the authored switched LED branch procedure.";
            if (definition.SourceCount != 1 || definition.TargetCount != (dualLed ? 5 : 4) ||
                !definition.Description.StartsWith(start, StringComparison.Ordinal) ||
                !definition.Description.Contains("330 ohm", StringComparison.Ordinal) ||
                !definition.Description.Contains("fixed 470 ohm resistor", StringComparison.Ordinal) ||
                !definition.Targets.Any(target => target.TargetComponentId == alias + "_Component" &&
                    target.RequiredPositiveTerminalId == alias + "_Input" &&
                    target.RequiredNegativeTerminalId == alias + "_Output"))
                return false;

            var red = definition.Targets.SingleOrDefault(target => target.TargetComponentId == "led");
            var green = definition.Targets.SingleOrDefault(target => target.TargetComponentId == "led_2");
            if (red == null || (dualLed && green == null)) return false;
            if (!ValidateReplacementSlot(layout, alias, out error)) return false;

            var power = definition.PowerSources[0];
            var pairs = new List<SparkNativeWiringPlan.WireStep>();
            void Add(string from, string to) => pairs.Add(new SparkNativeWiringPlan.WireStep { fromId = from, toId = to });
            Add(power.PositiveTerminalId, "SwitchInput");
            Add("SwitchOutput", alias + "_Input");
            Add(alias + "_Output", red.RequiredPositiveTerminalId);
            Add(red.RequiredNegativeTerminalId, power.NegativeTerminalId);
            Add("SwitchOutput", "Resistor_470_Input");
            if (dualLed)
            {
                Add("Resistor_470_Output", green.RequiredPositiveTerminalId);
                Add(green.RequiredNegativeTerminalId, power.NegativeTerminalId);
            }
            else Add("Resistor_470_Output", power.NegativeTerminalId);
            steps = pairs.ToArray();
            return true;
        }

        private static bool TryReadDividerRecipe(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            evidence = "";
            error = "The level's current definition does not match the authored switched divider procedure.";
            bool loaded = definition.LevelNumber == 19;
            string expected = loaded
                ? "From a switched 5 V DC supply, build a 330 ohm TOP resistor"
                : "From a 5 V switched DC source, build a series voltage divider";
            if (!definition.Description.StartsWith(expected, StringComparison.Ordinal) ||
                definition.SourceCount != 1 || definition.TargetCount != 5 ||
                !definition.Targets.Any(target => target.TargetComponentId == "R_TOP_Component") ||
                !definition.Targets.Any(target => target.TargetComponentId == "R_BOTTOM_Component") ||
                (loaded && !definition.Targets.Any(target => target.TargetComponentId == "R_LOAD_Component")))
                return false;

            var power = definition.PowerSources[0];
            var pairs = new List<SparkNativeWiringPlan.WireStep>();
            void Add(string from, string to) => pairs.Add(new SparkNativeWiringPlan.WireStep { fromId = from, toId = to });
            Add(power.PositiveTerminalId, "SwitchInput");
            Add("SwitchOutput", "R_TOP_Input");
            Add("R_TOP_Output", "R_BOTTOM_Input");
            Add("R_BOTTOM_Output", power.NegativeTerminalId);
            if (loaded)
            {
                Add("R_TOP_Output", "R_LOAD_Input");
                Add("R_LOAD_Output", power.NegativeTerminalId);
            }

            foreach (var pair in pairs)
                if (!layout.SceneBindings.IsTerminalIdDeclared(pair.fromId) || !layout.SceneBindings.IsTerminalIdDeclared(pair.toId))
                { error = $"The authored divider endpoints are incomplete: {pair.fromId} → {pair.toId}."; return false; }
            steps = pairs.ToArray();
            evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets";
            error = null;
            return true;
        }

        private static bool TryReadAuthoredDiodeTable(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            bool bridge = definition.LevelNumber == 26;
            string file = bridge ? "Game-Creations/Level Creations/Level-26/Level26_Creation_Process.md" :
                "Game-Creations/Level Creations/Level-27/Level27_Creation_Process.md";
            evidence = file + "#native wire table";
            string expected = bridge ? "Build a 5 V DC four-diode bridge rectifier." :
                "Build a 5 V DC diode-isolated reservoir circuit.";
            error = "The authored diode lesson definition or exact wire table is missing.";
            if (definition.SourceCount != 1 || definition.TargetCount != 6 ||
                !definition.Description.StartsWith(expected, StringComparison.Ordinal) || !File.Exists(file))
                return false;

            var rows = Regex.Matches(File.ReadAllText(file),
                @"(?m)^\|\s*([0-9]+)\s*\|\s*`([A-Za-z0-9_]+)`\s*\|\s*`([A-Za-z0-9_]+)`\s*\|[^\S\r\n]*\r?$");
            error = "The authoritative diagram does not provide a complete, uniquely ordered native wire table.";
            if (rows.Count != (bridge ? 10 : 8)) return false;
            var recipe = new SparkNativeWiringPlan.WireStep[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Groups[1].Value != (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) return false;
                recipe[i] = new SparkNativeWiringPlan.WireStep
                    { fromId = rows[i].Groups[2].Value, toId = rows[i].Groups[3].Value };
            }
            var slots = layout.GetComponentsInChildren<SparkShelfSlot>(true).Where(slot =>
                slot.Kind == SparkShelfSlotKind.Workstation && slot.EnableSmartBinding && slot.HasValidSmartBindingIds).ToArray();
            foreach (string id in recipe.SelectMany(wire => new[] { wire.fromId, wire.toId }).Distinct())
            {
                if (layout.SceneBindings.TryGetTerminal(id, out _)) continue;
                if (!layout.SceneBindings.IsTerminalIdDeclared(id) ||
                    slots.Count(slot => slot.RuntimeTerminalAId == id || slot.RuntimeTerminalBId == id) != 1)
                { error = $"The native workstation identity for {id} is unavailable or ambiguous."; return false; }
            }
            steps = recipe;
            error = null;
            return true;
        }

        internal static bool TryReadMissionWires(SparkLevelDefinition definition, SparkLevelLayout layout,
            out SparkNativeWiringPlan.WireStep[] steps, out string evidence, out string error)
        {
            steps = null;
            evidence = "";
            error = "No terminal-pair recipe was identified in the active layout's level controller.";
            var terminalBindings = new SerializedObject(layout.SceneBindings).FindProperty("terminals");
            int number = definition.LevelNumber;
            var ids = new Dictionary<SparkTerminal, string>();
            var ambiguous = new HashSet<SparkTerminal>();
            for (int i = 0; i < terminalBindings.arraySize; i++)
            {
                var item = terminalBindings.GetArrayElementAtIndex(i);
                var terminal = item.FindPropertyRelative("terminal").objectReferenceValue as SparkTerminal;
                string id = item.FindPropertyRelative("id").stringValue;
                if (!terminal || string.IsNullOrWhiteSpace(id)) continue;
                if (!ids.TryAdd(terminal, id)) ambiguous.Add(terminal);
            }
            if (number == 1 && definition.TargetCount == 1 && definition.SourceCount == 1 &&
                definition.Targets[0].Type == SparkLevelTarget.TargetType.LEDOn &&
                definition.Description.StartsWith("Connect supply positive to the fixed 150 ohm resistor input,", StringComparison.Ordinal))
            {
                var target = definition.Targets[0];
                var supply = definition.PowerSources[0];
                evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets";
                var candidate = new SparkNativeWiringPlan.WireStep[]
                {
                    new() { fromId = supply.PositiveTerminalId, toId = "Register_Input" },
                    new() { fromId = "Register_Output", toId = target.RequiredPositiveTerminalId },
                    new() { fromId = supply.NegativeTerminalId, toId = target.RequiredNegativeTerminalId }
                };
                foreach (var step in candidate)
                {
                    if (!layout.SceneBindings.TryGetTerminal(step.fromId, out var from) ||
                        !layout.SceneBindings.TryGetTerminal(step.toId, out var to) ||
                        !from.Owner || !to.Owner || from.SharesElectricalOwnerWith(to))
                    { error = "The authored starter circuit is missing the supply or LED bindings."; return false; }
                }
                steps = candidate;
                error = null;
                return true;
            }
            if (number == 2 && definition.TargetCount == 1 && definition.SourceCount == 1 &&
                definition.Targets[0].Type == SparkLevelTarget.TargetType.LEDOn &&
                definition.Description.Contains("POSETIVE TO LED ANODE", StringComparison.OrdinalIgnoreCase) &&
                definition.Description.Contains("NEGATIVE TO LED CATHHODE", StringComparison.OrdinalIgnoreCase))
            {
                var target = definition.Targets[0];
                var supply = definition.PowerSources[0];
                var candidate = new SparkNativeWiringPlan.WireStep[]
                {
                    new() { fromId = supply.PositiveTerminalId, toId = target.RequiredPositiveTerminalId },
                    new() { fromId = supply.NegativeTerminalId, toId = target.RequiredNegativeTerminalId }
                };
                if (candidate.Any(step => !layout.SceneBindings.TryGetTerminal(step.fromId, out var from) ||
                    !layout.SceneBindings.TryGetTerminal(step.toId, out var to) || !from.Owner || !to.Owner || from.SharesElectricalOwnerWith(to)))
                { error = "The authored Level 2 direct-supply instructions differ from the current LED terminal bindings."; return false; }
                steps = candidate;
                evidence = AssetDatabase.GetAssetPath(definition) + "#description, powerSources, targets";
                error = null;
                return true;
            }
            if (number == 11)
                return TryReadDistributionRecipe(definition, layout, out steps, out evidence, out error);
            if (number is 12 or 13)
                return TryReadReplacementNetwork(definition, layout, out steps, out evidence, out error);
            if (number is 14 or 15)
                return TryReadParallelLedRecipe(definition, layout, out steps, out evidence, out error);
            if (number == 16)
                error = "The objective reads Register_100_* on a static bound resistor while the authored replacement workstation publishes R_LIMIT_*. Reconcile which instance the evaluator and recipe should use.";
            if (number == 17)
                error = "Register_Slot_2 has no valid resistor terminal aliases; only the red and green branch workstations publish their authored aliases.";
            if (number is 18 or 19 && TryReadDividerRecipe(definition, layout, out steps, out evidence, out error))
                return true;
            if (number is 26 or 27)
                return TryReadAuthoredDiodeTable(definition, layout, out steps, out evidence, out error);

            // These two controllers express their topology inline in CheckWiring,
            // rather than in a GetAuthoredWireNets method or static pin table.
            if (number == 37)
            {
                var fixtures = layout.GetComponentsInChildren<SparkLevel37KelvinTest>(true);
                if (fixtures.Length != 1) { error = "Expected one native Kelvin fixture."; return false; }
                var d = fixtures[0];
                if (d.layout != layout || !d.source || !d.limiter || !d.leadPositive || !d.connector ||
                    !d.leadReturn || !d.senseMeter) { error = "Kelvin fixture has missing serialized parts."; return false; }
                evidence = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(d)) + "#CheckWiring";
                var pairs = new (SparkTerminal, SparkTerminal)[] {
                    (d.source.PositiveTerminal,d.limiter.TerminalA),
                    (d.limiter.TerminalB,d.leadPositive.TerminalA),
                    (d.leadPositive.TerminalB,d.connector.TerminalA),
                    (d.connector.TerminalB,d.leadReturn.TerminalA),
                    (d.leadReturn.TerminalB,d.source.NegativeTerminal),
                    (d.senseMeter.TerminalA,d.connector.TerminalA),
                    (d.senseMeter.TerminalB,d.connector.TerminalB)
                };
                return TryMapRecipe(layout, ids, ambiguous, pairs, out steps, out error);
            }
            if (number == 42)
            {
                var fixtures = layout.GetComponentsInChildren<SparkLevel42SarAdc>(true);
                if (fixtures.Length != 1) { error = "Expected one native SAR ADC fixture."; return false; }
                var d = fixtures[0];
                if (d.layout != layout || !d.source || !d.sensor || !d.link21 || !d.link10 || !d.termination ||
                    !d.terminationContact || !d.comparatorPlus || !d.comparatorMinus ||
                    d.bitOutputs == null || d.bitOutputs.Length != 3 || d.bitOutputs.Any(x => !x) ||
                    d.bitResistors == null || d.bitResistors.Length != 3 || d.bitResistors.Any(x => !x))
                { error = "SAR ADC fixture has missing serialized parts."; return false; }
                evidence = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(d)) + "#CheckWiring";
                var pairs = new (SparkTerminal, SparkTerminal)[] {
                    (d.bitOutputs[2],d.bitResistors[2].TerminalA),
                    (d.bitOutputs[1],d.bitResistors[1].TerminalA),
                    (d.bitOutputs[0],d.bitResistors[0].TerminalA),
                    (d.bitResistors[2].TerminalB,d.link21.TerminalA),
                    (d.link21.TerminalB,d.bitResistors[1].TerminalB),
                    (d.link21.TerminalB,d.link10.TerminalA),
                    (d.link10.TerminalB,d.bitResistors[0].TerminalB),
                    (d.link10.TerminalB,d.termination.TerminalA),
                    (d.terminationContact.OutputTerminal,d.source.NegativeTerminal),
                    (d.sensor.PositiveTerminal,d.comparatorPlus),
                    (d.bitResistors[2].TerminalB,d.comparatorMinus)
                };
                return TryMapRecipe(layout, ids, ambiguous, pairs, out steps, out error);
            }

            foreach (var mission in layout.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!mission) continue;
                var type = mission.GetType();
                string prefix = $"SparkLevel{number}";
                if (type.Namespace != "ProjectSpark.Gameplay" ||
                    !type.Name.StartsWith(prefix, StringComparison.Ordinal) || type.Name.Length == prefix.Length ||
                    char.IsDigit(type.Name[prefix.Length])) continue;
                var netMethod = type.GetMethod("GetAuthoredWireNets", BindingFlags.Instance | BindingFlags.NonPublic);
                if (netMethod != null)
                {
                    (SparkTerminal, SparkTerminal)[] edges;
                    try
                    {
                        edges = netMethod.Invoke(mission, null) switch
                        {
                            SparkTerminal[][] nets => nets.SelectMany(net => net.Skip(1).Select(pin => (net[0], pin))).ToArray(),
                            (SparkTerminal, SparkTerminal)[] terminalPairs => terminalPairs,
                            _ => Array.Empty<(SparkTerminal, SparkTerminal)>()
                        };
                    }
                    catch (TargetInvocationException)
                    {
                        evidence = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(mission)) + "#GetAuthoredWireNets";
                        error = "The bound mission could not resolve its authored net members from this prefab.";
                        return false;
                    }
                    if (edges.Length == 0) continue;
                    if (steps != null) { error = "Multiple bound mission controllers provide wire recipes."; steps = null; return false; }
                    evidence = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(mission)) + "#GetAuthoredWireNets";
                    if (!TryMapRecipe(layout, ids, ambiguous, edges, out steps, out error)) return false;
                    continue;
                }
                const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var field = type.GetField("RequiredWires", Static) ?? type.GetField("Wires", Static) ?? type.GetField("Wiring", Static);
                var serialized = new SerializedObject(mission);
                var pins = serialized.FindProperty("pins") ?? serialized.FindProperty("wirePins");
                if (pins == null || !pins.isArray) continue;
                (int, int)[] pairs = null;
                string sourceMember = null;
                if (field != null && field.IsInitOnly && field.FieldType == typeof(ValueTuple<int, int>[]))
                {
                    pairs = (ValueTuple<int, int>[])field.GetValue(null);
                    sourceMember = field.Name;
                }
                else if (TryReadCommissioningPairs(type, pins.arraySize, out pairs))
                    sourceMember = "CheckWiring";
                else if (number >= 88 && number <= 93 && type.Name == prefix + "Process")
                {
                    // These evaluators authorize one edge per consecutive pin pair in ReadWires.
                    var counts = type.GetField("connected", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (counts?.GetValue(mission) is bool[] links && links.Length * 2 == pins.arraySize)
                    {
                        pairs = Enumerable.Range(0, links.Length).Select(i => (i * 2, i * 2 + 1)).ToArray();
                        sourceMember = "ReadWires";
                    }
                }
                if (pairs == null || pairs.Length == 0) continue;
                string source = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(mission));
                evidence = $"{source}#{sourceMember}";
                var terminalEdges = new (SparkTerminal, SparkTerminal)[pairs.Length];
                for (int i = 0; i < pairs.Length; i++)
                {
                    var (a, b) = pairs[i];
                    if (a < 0 || b < 0 || a >= pins.arraySize || b >= pins.arraySize)
                    { error = $"Authored pair {i + 1} names a missing serialized pin."; return false; }
                    terminalEdges[i] = (pins.GetArrayElementAtIndex(a).objectReferenceValue as SparkTerminal,
                        pins.GetArrayElementAtIndex(b).objectReferenceValue as SparkTerminal);
                }
                if (steps != null) { error = "Multiple bound mission controllers provide wire recipes."; steps = null; return false; }
                if (!TryMapRecipe(layout, ids, ambiguous, terminalEdges, out steps, out error)) return false;
            }
            if (steps == null) return false;
            error = null;
            return true;
        }

        private static bool TryMapRecipe(SparkLevelLayout layout, Dictionary<SparkTerminal, string> ids,
            HashSet<SparkTerminal> ambiguous, IReadOnlyList<(SparkTerminal from, SparkTerminal to)> edges,
            out SparkNativeWiringPlan.WireStep[] steps, out string error)
        {
            steps = null;
            error = null;
            var mapped = new SparkNativeWiringPlan.WireStep[edges.Count];
            var seen = new HashSet<(string, string)>();
            var endpointCounts = new Dictionary<SparkTerminal, int>();
            for (int i = 0; i < edges.Count; i++)
            {
                var (from, to) = edges[i];
                if (!from || !to || !from.Owner || !to.Owner || from == to ||
                    !from.transform.IsChildOf(layout.transform) || !to.transform.IsChildOf(layout.transform) ||
                    ambiguous.Contains(from) || ambiguous.Contains(to) ||
                    !ids.TryGetValue(from, out string fromId) || !ids.TryGetValue(to, out string toId))
                { error = $"Authored pair {i + 1} lacks two unique, layout-owned terminal bindings."; return false; }
                if (from.SharesElectricalOwnerWith(to))
                { error = $"Authored pair {i + 1} ({fromId} → {toId}) would bypass an electrical owner."; return false; }
                if (!from.Owner.InteractionsEnabled || !to.Owner.InteractionsEnabled)
                { error = $"Authored pair {i + 1} ({fromId} → {toId}) uses a disabled interaction owner."; return false; }
                var key = string.CompareOrdinal(fromId, toId) < 0 ? (fromId, toId) : (toId, fromId);
                if (!seen.Add(key)) { error = $"The mission repeats authored pair {i + 1}."; return false; }
                if (ExceedsCapacity(from) || ExceedsCapacity(to))
                { error = $"Authored pair {i + 1} ({fromId} → {toId}) exceeds a terminal's wire capacity."; return false; }
                mapped[i] = new SparkNativeWiringPlan.WireStep { fromId = fromId, toId = toId };
            }
            steps = mapped;
            return true;

            bool ExceedsCapacity(SparkTerminal terminal)
            {
                endpointCounts.TryGetValue(terminal, out int count);
                endpointCounts[terminal] = ++count;
                return count > terminal.MaxConnections;
            }
        }

        private static bool TryReadCommissioningPairs(Type mission, int count, out (int, int)[] pairs)
        {
            // Commissioned topology from the native CheckWiring methods. Crossed pairs are fault cases.
            pairs = mission.Name switch
            {
                "SparkLevel43PositionControl" when count == 12 =>
                    new[] { (0, 2), (1, 3), (4, 5), (6, 7), (8, 9), (10, 11) },
                "SparkLevel44Encoder" when count == 10 =>
                    new[] { (0, 2), (1, 3), (4, 5), (6, 7), (8, 9) },
                "SparkLevel46Sync" when count == 24 =>
                    Enumerable.Range(0, 12).Select(i => (i * 2, i * 2 + 1)).ToArray(),
                "SparkLevel47Tension" when count == 28 =>
                    Enumerable.Range(0, 12).Select(i => (i * 2, i * 2 + 1))
                        .Concat(new[] { (0, 24), (2, 25), (26, 27) }).ToArray(),
                _ => null
            };
            return pairs != null;
        }

        private static void ExportDraft(int number, SparkLevelLayout layout, string revision,
            SparkNativeWiringPlan.WireStep[] steps, string source)
        {
            var draft = new SparkNativeWiringPlan.RecordedDraft { levelNumber = number, layoutName = layout.name, wires = steps };
            string folder = Path.Combine(Reports, "Drafts");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"Level_{number:000}.json"), JsonUtility.ToJson(draft, true));
            File.WriteAllLines(Path.Combine(folder, $"Level_{number:000}_Evidence.txt"),
                new[] { source, AssetDatabase.GetAssetPath(layout), revision });
        }

        private static void Scan(LevelGamePlayManager manager, bool generate)
        {
            Directory.CreateDirectory(Reports);
            var plans = Plans();
            var rows = new List<string> { "Level,ID,DefinitionGUID,Layout,Revision,Category,Objectives,InventorySlots,Components,TerminalBindings,PlanSource,PlanState,Validation,ApprovedActions,MissingBindings,UnsupportedTools,Evaluator,ExecutionTest,Reason" };
            int scanned = 0, approved = 0;
            var campaignLevels = manager.GetCampaignLevelIndices().Select(manager.GetLevel).Where(level => level).ToArray();
            int count = Math.Max(130, campaignLevels.Length == 0 ? 0 : campaignLevels.Max(level => level.LevelNumber));
            for (int number = 1; number <= count; number++)
            {
                if (!TryFindLevel(manager, number, out var definition, out var layout))
                { rows.Add(Csv(number, definition ? definition.LevelId : "", "", "", "", "Unknown", 0, 0, 0, 0, "",
                    "Blocked", "Missing or ambiguous definition/layout", 0, "", "", "", "NOT TESTED", "Resolve campaign mapping.")); continue; }
                scanned++;
                var bindings = layout.SceneBindings;
                var slots = layout.GetComponentsInChildren<SparkShelfSlot>(true);
                var components = layout.GetComponentsInChildren<SparkElectronicObject>(true);
                var behaviours = layout.GetComponentsInChildren<MonoBehaviour>(true);
                var records = behaviours
                    .Where(record => record && record.GetType().Namespace?.StartsWith("ProjectSpark.Level", StringComparison.Ordinal) == true)
                    .Select(record => record.GetType().Name).Distinct().OrderBy(name => name, StringComparer.Ordinal).ToArray();
                var boardSources = new List<string>();
                foreach (var behaviour in behaviours)
                {
                    if (!behaviour || behaviour.GetType().Namespace != "ProjectSpark.Gameplay" ||
                        !behaviour.GetType().Name.StartsWith("SparkLevel", StringComparison.Ordinal)) continue;
                    var board = new SerializedObject(behaviour);
                    var routes = board.FindProperty("routes");
                    if (routes == null || !routes.isArray || routes.arraySize == 0) continue;
                    var route = routes.GetArrayElementAtIndex(0);
                    var from = route.FindPropertyRelative("from");
                    var to = route.FindPropertyRelative("to");
                    if (from?.propertyType == SerializedPropertyType.ObjectReference &&
                        to?.propertyType == SerializedPropertyType.ObjectReference &&
                        from.objectReferenceValue is SparkTerminal && to.objectReferenceValue is SparkTerminal)
                    {
                        var parts = board.FindProperty("parts");
                        int partCount = parts != null && parts.isArray ? parts.arraySize : 0;
                        string script = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(behaviour));
                        boardSources.Add($"{script} | {routes.arraySize} explicit board routes | {partCount} authored part slots");
                    }
                }
                bool boardPlacement = records.Any(name => name.EndsWith("PlacementSlot", StringComparison.Ordinal) ||
                    name.EndsWith("PlacementTarget", StringComparison.Ordinal)) || boardSources.Count > 0;
                bool unresolvedTask = records.Any(name => name.IndexOf("BlockedTask", StringComparison.Ordinal) >= 0 ||
                    name.IndexOf("Unverified", StringComparison.Ordinal) >= 0) || boardSources.Count > 0;
                string revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout);
                string validation = !definition.Validate(out string rule) ? rule :
                    !bindings ? "No layout-owned binding" : !bindings.Validate(out string bindingError) ? bindingError : "Authored structure validated";
                var levelPlans = plans.Where(p => p.LevelNumber == number && p.LayoutName == layout.name).ToArray();
                var authorized = levelPlans.Where(p => p.IsApproved).ToArray();
                var plan = authorized.Length == 1 ? authorized[0] : null;
                SparkNativeWiringPlan.WireStep[] missionSteps = null;
                string missionEvidence = "", missionProblem = null;
                bool hasMissionDraft = !plan && bindings && validation == "Authored structure validated" &&
                    TryReadMissionWires(definition, layout, out missionSteps, out missionEvidence, out missionProblem);
                string sourceEvidence = plan ? plan.SchematicReference : missionEvidence;
                if (sourceEvidence?.IndexOf(".cs#", StringComparison.OrdinalIgnoreCase) >= 0)
                    revision = SparkNativeWiringPlan.AuthoredRevision(definition, layout, sourceEvidence);
                string reason = authorized.Length > 1 ? "Duplicate approved plans." :
                    plan ? ValidateSteps(plan, layout) : hasMissionDraft
                        ? $"{missionSteps.Length} native terminal pairs from the bound mission evaluator require explicit review."
                        : !string.IsNullOrEmpty(missionEvidence) ? missionProblem : boardSources.Count > 0
                        ? "Bound board routes require board-native placement, copper/via and diagnostic stages."
                        : unresolvedTask
                        ? "Authored engineering records contain blocked or unverified tasks and no approved native action recipe."
                        : "No reviewed terminal pair recipe for this layout.";
                if (plan && reason == null && (!plan.MatchesReviewedLayout(definition, layout, out reason) ||
                    !plan.ValidateStoredAuthoredRevision(out reason))) reason ??= "Authored revision changed.";
                string state = plan && reason == null ? "Approved" :
                    authorized.Length > 1 || levelPlans.Any(p => p.HasRecordedApproval && !p.IsApproved) ||
                    plan && plan.HasRevisionReview ? "Invalidated" :
                    levelPlans.Length > 0 ? "NeedsReview" : hasMissionDraft ? "GeneratedDraft" :
                    unresolvedTask || !string.IsNullOrEmpty(missionEvidence) ? "Blocked" : "Missing";
                if (state == "Approved") approved++;
                if (generate && plan && ValidateSteps(plan, layout) == null)
                    ExportDraft(number, layout, revision, plan.Wires.ToArray(),
                        $"{AssetDatabase.GetAssetPath(plan)} | {plan.SchematicReference}");
                else if (generate && state == "GeneratedDraft")
                    ExportDraft(number, layout, revision, missionSteps, missionEvidence);
                var categories = new List<string>();
                if (bindings && bindings.TerminalBindingCount > 0) categories.Add("Native electrical wiring");
                if (slots.Any(s => s && s.Kind == SparkShelfSlotKind.Workstation)) categories.Add("Component placement");
                if (components.Any(component => component is SparkInstrument)) categories.Add("Electrical measurement equipment");
                if (components.Any(component => component is SparkSwitch)) categories.Add("Switch/device operation");
                if (definition.RequireHealthyInstalledResistors || definition.RequiredHealthyResistorIds?.Length > 0)
                    categories.Add("Circuit repair");
                if (boardPlacement) categories.Add("Board assembly records");
                if (unresolvedTask) categories.Add("Blocked authored engineering tasks");
                if (categories.Count == 0) categories.Add("Other authored task");
                rows.Add(Csv(number, definition.LevelId, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(definition)),
                    AssetDatabase.GetAssetPath(layout), revision, string.Join(" + ", categories), definition.TargetCount, slots.Length, components.Length,
                    bindings ? bindings.TerminalBindingCount : 0,
                    plan ? $"{AssetDatabase.GetAssetPath(plan)} | {plan.SchematicReference}" :
                    !string.IsNullOrEmpty(missionEvidence) ? missionEvidence : string.Join(" | ", boardSources.Concat(records)),
                    state, validation, state == "Approved" ? plan.Wires.Count : 0, validation == "Authored structure validated" ? "" : validation,
                    boardPlacement ? "Board actions require native tools, authoritative mappings and review" :
                    slots.Length > 0 ? "Autonomous placement requires a reviewed native action recipe" : "",
                    nameof(LevelGamePlayManager), "NOT TESTED by campaign scan", reason));
            }
            File.WriteAllLines(Path.Combine(Reports, "CampaignCoverage.csv"), rows);
            File.WriteAllText(Path.Combine(Reports, "Level_1_to_130_Coverage.md"),
                $"# Campaign coverage\n\nResolved {scanned}/{count} campaign definitions and authored layouts. " +
                $"{approved} layouts have a unique current revision review. See CampaignCoverage.csv for the per-level evidence. " +
                "An asset audit does not establish native construction or completed gameplay.\n");
        }

        private static string Csv(params object[] fields) =>
            string.Join(",", fields.Select(value => "\"" + (value?.ToString() ?? "").Replace("\"", "\"\"") + "\""));

        public void OnPreprocessBuild(BuildReport report)
        {
            foreach (var plan in Plans().Where(plan => plan.HasRevisionReview))
                if (!plan.ValidateStoredAuthoredRevision(out string reason))
                    throw new BuildFailedException($"{plan.name}: {reason}");
        }
    }
}
