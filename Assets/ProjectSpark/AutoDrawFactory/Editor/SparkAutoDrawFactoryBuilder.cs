#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    internal static class SparkAutoDrawFactoryBuilder
    {
        internal const string Recipes = "Assets/ProjectSpark/AutoDrawFactory/AuthoringRecipes";
        internal const string Plans = "Assets/ProjectSpark/AutoDrawFactory/Resources/SparkAutoDrawFactory";
        internal const string ReportFolder = "Reports/SuperAI_v23";
        private const string EditorPref = "ProjectSpark.AutoDrawFactory.AutoSync.v22";
        internal static bool AutoSync { get => EditorPrefs.GetBool(EditorPref, true); set => EditorPrefs.SetBool(EditorPref, value); }

        internal sealed class LevelCandidate
        {
            internal int level;
            internal SparkLevelDefinition definition;
            internal SparkLevelLayout layout;
            internal GameObject prefab => layout ? layout.gameObject : null;
            internal string sourcePath, layoutPath, bindingIssue, definitionGuid, layoutGuid;
        }

        internal sealed class Assessment
        {
            internal LevelCandidate candidate;
            internal SparkAutoDrawSource selected;
            internal List<SparkAutoDrawSource> sources = new();
            internal List<SparkAutoDrawStep> steps = new();
            internal List<string> issues = new();
            internal string revision, layoutRevision, note;
            internal SparkAutoDrawPlanState state;
            internal SparkNativeWiringPlan.RecordedDraft native;
        }

        internal static List<LevelCandidate> Discover()
        {
            var levels = new List<LevelCandidate>();
            SparkUniversalConstructionEditor.WithCampaign(manager =>
            {
                foreach (var group in manager.GetCampaignLevelIndices().Select(manager.GetLevel)
                    .Where(definition => definition).Distinct().GroupBy(definition => definition.LevelNumber).OrderBy(group => group.Key))
                {
                    var definition = group.First();
                    var layout = manager.LayoutLoader ? manager.LayoutLoader.GetAuthoredPrefab(definition) : null;
                    string definitionPath = AssetDatabase.GetAssetPath(definition), layoutPath = AssetDatabase.GetAssetPath(layout);
                    string issue = null;
                    if (group.Count() != 1) issue = "Campaign registers multiple definitions for this level.";
                    else if (!layout || layout.LevelDefinition != definition || string.IsNullOrEmpty(layoutPath))
                        issue = "The gameplay loader does not resolve an exact authored layout prefab for this definition.";
                    else if (!layout.SceneBindings) issue = "The authored layout has no SparkLevelSceneBindings.";
                    levels.Add(new LevelCandidate
                    {
                        level = group.Key, definition = definition, layout = layout, sourcePath = definitionPath,
                        layoutPath = layoutPath, bindingIssue = issue, definitionGuid = AssetDatabase.AssetPathToGUID(definitionPath),
                        layoutGuid = AssetDatabase.AssetPathToGUID(layoutPath)
                    });
                }
            });
            return levels;
        }

        private static string RecipePath(int level) => $"{Recipes}/Level_{level:D3}_Recipe.asset";
        private static string PlanPath(int level) => $"{Plans}/Level_{level:D3}_AutoDraw.asset";
        internal static SparkAutoDrawRecipe GetRecipe(int level) => AssetDatabase.LoadAssetAtPath<SparkAutoDrawRecipe>(RecipePath(level));
        internal static SparkAutoDrawPlan GetPlan(int level) => AssetDatabase.LoadAssetAtPath<SparkAutoDrawPlan>(PlanPath(level));

        internal static Assessment Assess(LevelCandidate level, SparkAutoDrawSourceDiscovery discovery)
        {
            var result = new Assessment { candidate = level };
            string bindingIssue = level.bindingIssue;
            if (level.layout && level.layout.SceneBindings && bindingIssue == null &&
                !level.layout.SceneBindings.Validate(out var currentIssue)) bindingIssue = currentIssue;
            if (!level.layout || !level.layout.SceneBindings || bindingIssue != null)
            {
                result.issues.Add(bindingIssue ?? "Missing exact layout prefab or native scene bindings.");
                result.state = SparkAutoDrawPlanState.Blocked;
                return result;
            }

            result.sources = discovery.Read(level);
            if (level.level == 20)
            {
                result.selected = result.sources.FirstOrDefault(source => source.nativeApproved);
                result.state = result.selected == null ? SparkAutoDrawPlanState.Blocked : SparkAutoDrawPlanState.Imported;
                result.note = "Protected native workflow. Factory writes are disabled.";
                return result;
            }

            var recipe = GetRecipe(level.level);
            bool manual = IsManual(recipe, result.sources);
            var actionable = result.sources.Where(source => source.steps.Count > 0).ToList();
            result.selected = actionable.FirstOrDefault(source => source.layout == level.layout.name) ?? actionable.FirstOrDefault();
            if (manual)
            {
                result.selected = new SparkAutoDrawSource
                {
                    path = RecipePath(level.level), layout = recipe.layoutName, evidence = recipe.authoringEvidence,
                    format = "Manual Factory recipe", steps = recipe.steps, level = level.level
                };
                result.sources.Insert(0, result.selected);
                if (recipe.layoutPrefab != level.prefab || recipe.levelNumber != level.level)
                    result.issues.Add("Manual recipe does not reference the exact campaign-bound layout and level.");
            }
            if (result.selected == null)
            {
                string issue = result.sources.Select(source => source.blocker).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
                result.issues.Add(issue ?? "No authored construction action records for the campaign-bound definition and layout.");
                result.state = SparkAutoDrawPlanState.MissingSource;
                return result;
            }

            var primary = result.selected;
            if (primary.layout != level.layout.name) result.issues.Add("Source layout identity differs from the gameplay registration.");
            if (!string.IsNullOrWhiteSpace(primary.blocker)) result.issues.Add(primary.blocker);
            var primaryPairs = Pairs(primary.steps);
            foreach (var other in actionable)
            {
                if (other == primary || other.layout != primary.layout || other.blocker != null ||
                    primaryPairs.Count == 0 || !other.steps.Any(IsWire)) continue;
                if (!primaryPairs.SetEquals(Pairs(other.steps)))
                    result.issues.Add("Conflicting exact terminal pairs in " + primary.path + " and " + other.path + ".");
                else if (other.native != null && primary.native != null && other.native.replacement != null &&
                    primary.native.replacement != null &&
                    JsonUtility.ToJson(primary.native.replacement) != JsonUtility.ToJson(other.native.replacement))
                    result.issues.Add("Conflicting native resistor specifications in " + primary.path + " and " + other.path + ".");
            }

            string authoredEvidence = string.IsNullOrWhiteSpace(primary.evidence) ? primary.path : primary.evidence;
            result.layoutRevision = SparkNativeWiringPlan.AuthoredRevision(level.definition, level.layout, authoredEvidence);
            if (string.IsNullOrEmpty(result.layoutRevision))
                result.issues.Add("An authored definition, layout dependency or source reference cannot be hashed.");
            var steps = primary.steps.Select(step => step == null ? null :
                JsonUtility.FromJson<SparkAutoDrawStep>(JsonUtility.ToJson(step))).ToList();
            if (steps.Count > 0 && !steps.Any(step => step?.action == SparkAutoDrawActionKind.VerifyObjective))
                steps.Add(new SparkAutoDrawStep
                {
                    id = "official-evaluation", action = SparkAutoDrawActionKind.VerifyObjective, targetId = level.definition.LevelId,
                    dependsOn = string.Join(",", steps.Where(step => step != null).Select(step => step.id)),
                    evidence = level.sourcePath + "#targets",
                    verification = $"Read all {level.definition.TargetCount} objective results from LevelGamePlayManager."
                });
            result.steps = ValidateAndOrder(level, steps, primary, result.layoutRevision, result.issues);
            result.native = BuildNativeDraft(level, result, authoredEvidence);

            result.revision = Revision(result);
            result.state = result.issues.Count == 0 && result.native != null ? SparkAutoDrawPlanState.Draft :
                result.steps.Count == 0 ? SparkAutoDrawPlanState.MissingSource :
                result.steps.Any(step => !string.IsNullOrEmpty(step.blockedReason)) ?
                    SparkAutoDrawPlanState.Blocked : SparkAutoDrawPlanState.NeedsEvidence;
            return result;
        }

        private static bool IsManual(SparkAutoDrawRecipe recipe, IEnumerable<SparkAutoDrawSource> sources)
        {
            if (!recipe || recipe.steps == null || recipe.steps.Count == 0) return false;
            if (!string.IsNullOrEmpty(recipe.generatedDigest))
                return RecipeDigest(recipe) != recipe.generatedDigest;
            if (recipe.levelNumber == 1 && (recipe.authoringEvidence ?? "").StartsWith("LEGACY_NATIVE_PLAN|", StringComparison.Ordinal))
            {
                var existing = sources.FirstOrDefault(source => source.nativeApproved);
                string expected = existing == null ? null : "LEGACY_NATIVE_PLAN|" + existing.path + "|";
                if (expected != null && recipe.authoringEvidence.StartsWith(expected, StringComparison.Ordinal) &&
                    recipe.steps.Count == existing.steps.Count && recipe.steps.Zip(existing.steps, (old, imported) =>
                        old != null && old.action == imported.action && old.fromId == imported.fromId && old.toId == imported.toId &&
                        old.id?.Replace('_', '-') == imported.id &&
                        (old.dependsOn ?? "").Replace('_', '-') == (imported.dependsOn ?? "")).All(matches => matches))
                    return false;
            }
            return true;
        }

        private static bool IsWire(SparkAutoDrawStep step) => step?.action == SparkAutoDrawActionKind.NativeWire;

        private static HashSet<string> Pairs(IEnumerable<SparkAutoDrawStep> steps) => steps.Where(IsWire)
            .Select(step => string.CompareOrdinal(step.fromId, step.toId) < 0
                ? step.fromId + "\n" + step.toId : step.toId + "\n" + step.fromId).ToHashSet(StringComparer.Ordinal);

        private static List<SparkAutoDrawStep> ValidateAndOrder(LevelCandidate level, List<SparkAutoDrawStep> steps,
            SparkAutoDrawSource source, string layoutRevision, List<string> issues)
        {
            var bindings = level.layout.SceneBindings;
            var byId = new Dictionary<string, SparkAutoDrawStep>(StringComparer.Ordinal);
            var ordered = new List<SparkAutoDrawStep>();
            var marks = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var step in steps)
            {
                if (step == null || string.IsNullOrWhiteSpace(step.id) || !byId.TryAdd(step.id, step))
                {
                    issues.Add("Blank, duplicate or missing action ID: " + step?.id);
                    continue;
                }
                step.levelNumber = level.level;
                step.layoutRevision = layoutRevision;
                if (string.IsNullOrWhiteSpace(step.nativeTool)) step.nativeTool = Tool(step.action);
                if (string.IsNullOrWhiteSpace(step.preconditions)) step.preconditions = "Exact active authored layout and verified action dependencies.";
                if (string.IsNullOrWhiteSpace(step.safety)) step.safety = IsWire(step) ? "Isolate electrical power before using the player Wire Tool." :
                    "Follow the native tool's authorization and interlocks.";
                if (string.IsNullOrWhiteSpace(step.verification)) step.verification = IsWire(step) ? "SparkCircuitSystem confirms the exact live terminal pair." : "Verify native state.";
                if (string.IsNullOrWhiteSpace(step.postconditions)) step.postconditions = step.verification;
                if (string.IsNullOrWhiteSpace(step.retryPolicy)) step.retryPolicy = "Stop on rejection or timeout. A new request reconciles native state.";
                if (string.IsNullOrWhiteSpace(step.failureDiagnostics)) step.failureDiagnostics = "Report the action ID and native rejection or readback.";
                if (string.IsNullOrWhiteSpace(step.evidence) ||
                    step.evidence.Split('|').Any(value => !File.Exists(SparkAutoDrawSourceDiscovery.SourcePath(value))))
                    Block(step, "Missing row-level authored evidence.");
                if (IsWire(step))
                {
                    if (string.IsNullOrWhiteSpace(step.fromId) || string.IsNullOrWhiteSpace(step.toId) || step.fromId == step.toId ||
                        !bindings.IsTerminalIdDeclared(step.fromId) || !bindings.IsTerminalIdDeclared(step.toId))
                        Block(step, $"Invalid or undeclared terminal pair {step.fromId} → {step.toId}.");
                    else if (bindings.TryGetTerminal(step.fromId, out var a) && bindings.TryGetTerminal(step.toId, out var b) &&
                        (!a || !b || !a.Owner || !b.Owner || a == b || a.SharesElectricalOwnerWith(b) ||
                         !a.transform.IsChildOf(level.layout.transform) || !b.transform.IsChildOf(level.layout.transform)))
                        Block(step, $"Terminal pair {step.fromId} → {step.toId} violates native ownership.");
                }
                else if (step.action == SparkAutoDrawActionKind.Unsupported)
                    Block(step, "No typed native adapter is available for this operation.");
                else if (step.action != SparkAutoDrawActionKind.VerifyObjective && source.native == null)
                    Block(step, "No autonomous native binding for this authored action.");
                if (!string.IsNullOrEmpty(step.blockedReason)) issues.Add(step.id + ": " + step.blockedReason);
            }
            foreach (var step in steps)
                if (step != null && !string.IsNullOrWhiteSpace(step.id) && byId.TryGetValue(step.id, out var unique) && unique == step)
                    Visit(step);
            return ordered;

            void Visit(SparkAutoDrawStep step)
            {
                if (marks.TryGetValue(step.id, out int state))
                {
                    if (state == 1) issues.Add("Action dependency cycle at " + step.id + ".");
                    return;
                }
                marks[step.id] = 1;
                foreach (string dependency in (step.dependsOn ?? "").Split(',').Select(value => value.Trim()).Where(value => value.Length > 0))
                    if (byId.TryGetValue(dependency, out var previous)) Visit(previous);
                    else issues.Add(step.id + ": prerequisite " + dependency + " is missing.");
                marks[step.id] = 2;
                ordered.Add(step);
            }
        }

        private static void Block(SparkAutoDrawStep step, string reason)
        {
            if (string.IsNullOrWhiteSpace(step.blockedReason)) step.blockedReason = reason;
        }

        private static string Tool(SparkAutoDrawActionKind kind) => kind switch
        {
            SparkAutoDrawActionKind.NativeWire or SparkAutoDrawActionKind.RemoveWire or SparkAutoDrawActionKind.RouteCopper
                or SparkAutoDrawActionKind.InstallJumper => "Player Wire Tool and Spark original hand",
            SparkAutoDrawActionKind.InstallResistor or SparkAutoDrawActionKind.PlaceComponent => "Native workstation and shelf",
            SparkAutoDrawActionKind.FitBoardPart or SparkAutoDrawActionKind.SolderBoardPart or SparkAutoDrawActionKind.PlateVia =>
                "Authored board panel",
            SparkAutoDrawActionKind.VerifyObjective => "LevelGamePlayManager",
            _ => "Authored gameplay controller"
        };

        private static SparkNativeWiringPlan.RecordedDraft BuildNativeDraft(LevelCandidate level, Assessment result, string evidence)
        {
            var native = result.selected.native;
            if (native?.boardProcedure is { } board && board != SparkNativeWiringPlan.BoardProcedure.None)
            {
                if (!SparkUniversalConstructionEditor.TryReadBoardProcedure(level.definition, level.layout, board,
                        out _, out string boardIssue)) result.issues.Add(boardIssue ?? "The native board contract is unavailable.");
                if (board == SparkNativeWiringPlan.BoardProcedure.DigitalNexusIsolated)
                    result.issues.Add("Isolated assembly covers only the first two official targets. Full commissioning is required.");
                return native;
            }

            var wires = result.steps.Where(IsWire).Select(step => new SparkNativeWiringPlan.WireStep
                { fromId = step.fromId, toId = step.toId }).ToArray();
            if (wires.Length == 0) return null;
            if (native == null && result.steps.Any(step => !IsWire(step) && step.action != SparkAutoDrawActionKind.VerifyObjective))
            {
                result.issues.Add("The authored sequence needs one or more native action adapters before approval.");
                return null;
            }
            native ??= new SparkNativeWiringPlan.RecordedDraft { levelNumber = level.level, layoutName = level.layout.name, wires = wires };
            if (native.replacement != null && (!SparkUniversalConstructionEditor.TryReadReplacementAction(level.definition, level.layout,
                out var expected, out string problem) || JsonUtility.ToJson(expected) != JsonUtility.ToJson(native.replacement)))
                result.issues.Add(problem ?? "The resistor recipe does not match the authored workstation, tool and stock bindings.");
            if (native.workstationProcedure && !SparkWorkstationVerification.TryRead(level.definition, level.layout, out _, out string workstationIssue))
                result.issues.Add(workstationIssue ?? "The native workstation contract is unavailable.");

            var bindings = level.layout.SceneBindings;
            var supplied = native.replacement == null ? new HashSet<string>() :
                new HashSet<string> { native.replacement.inputId, native.replacement.outputId };
            if (native.workstationProcedure && level.level is 21 or 25)
                foreach (var part in SparkWorkstationConstruction.Parts(level.level))
                {
                    supplied.Add(part.InputId);
                    supplied.Add(part.OutputId);
                }
            foreach (var step in result.steps.Where(IsWire))
                foreach (string id in new[] { step.fromId, step.toId }.Distinct())
                    if (!string.IsNullOrEmpty(id) && bindings.IsTerminalIdDeclared(id) && !bindings.TryGetTerminal(id, out _) &&
                        !supplied.Contains(id))
                    {
                        Block(step, "Runtime terminal has no supported producer: " + id);
                        result.issues.Add(step.id + ": runtime terminal " + id + " needs its authored placement or binding provider.");
                    }

            var check = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            try
            {
                check.LoadDraft(native);
                if (!check.ValidateStructure(out string error)) result.issues.Add(error);
            }
            finally { UnityEngine.Object.DestroyImmediate(check); }
            return native;
        }

        private static string Revision(Assessment assessment)
        {
            var source = assessment.selected;
            var data = new StringBuilder().Append(assessment.candidate.definitionGuid).Append('\n')
                .Append(assessment.candidate.layoutGuid).Append('\n').Append(assessment.layoutRevision).Append('\n')
                .Append(source.revision).Append('\n').Append(SparkAutoDrawDigest.Actions(assessment.steps));
            var paths = new[] { source.path }.Concat((source.evidence ?? "").Split('|'))
                .Concat(assessment.steps.SelectMany(step => (step.evidence ?? "").Split('|')))
                .Select(SparkAutoDrawSourceDiscovery.SourcePath).Where(path => path != RecipePath(assessment.candidate.level) && File.Exists(path))
                .Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal);
            foreach (string path in paths)
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                using var file = File.OpenRead(path);
                data.Append('\n').Append(path).Append(':').Append(BitConverter.ToString(sha.ComputeHash(file)));
            }
            return SparkAutoDrawDigest.Calculate(data.ToString());
        }

        internal static string CaptureEngineeringInputs(Assessment assessment, Dictionary<string, string> scanCache = null)
        {
            var level = assessment.candidate;
            var primary = assessment.selected;
            if (primary == null || level.level == 20) return null;
            var paths = new[] { primary.path }.Concat((primary.evidence ?? "").Split('|'))
                .Concat(assessment.steps.SelectMany(step => (step.evidence ?? "").Split('|')))
                .Where(path => SparkAutoDrawSourceDiscovery.SourcePath(path) != RecipePath(level.level));
            return SparkEngineeringSourceRevision.Capture(level.definition, level.layout, paths, scanCache);
        }

        internal static string EngineeringRevision(Assessment assessment, string inputs = null)
        {
            inputs ??= CaptureEngineeringInputs(assessment);
            if (string.IsNullOrEmpty(inputs)) return null;
            var steps = assessment.steps.Select(step =>
            {
                var copy = JsonUtility.FromJson<SparkAutoDrawStep>(JsonUtility.ToJson(step));
                copy.layoutRevision = null;
                return copy;
            });
            return SparkAutoDrawDigest.Calculate(inputs + SparkAutoDrawDigest.Actions(steps));
        }

        private static string RecipeDigest(SparkAutoDrawRecipe recipe) => SparkAutoDrawDigest.Calculate(
            recipe.levelNumber + "\n" + recipe.layoutName + "\n" + AssetDatabase.GetAssetPath(recipe.layoutPrefab) +
            "\n" + recipe.authoringEvidence + "\n" + SparkAutoDrawDigest.Actions(recipe.steps));

        internal static string Generate(LevelCandidate level)
        {
            if (level == null) return "No selected level.";
            var result = Assess(level, new SparkAutoDrawSourceDiscovery());
            Persist(result);
            AssetDatabase.SaveAssets();
            return result.note;
        }

        internal static void Persist(Assessment result)
        {
            var level = result.candidate;
            if (level.level == 20) return;
            var plan = GetPlan(level.level);
            if (plan && plan.HasRecordedReview)
            {
                if (result.state != SparkAutoDrawPlanState.Draft || plan.PayloadWasEdited ||
                    !plan.MatchesAuthoredRevision(result.revision, () => EngineeringRevision(result)))
                {
                    if (plan.State != SparkAutoDrawPlanState.Invalidated)
                    {
                        plan.EditorMarkStale();
                        EditorUtility.SetDirty(plan);
                        AssetDatabase.SaveAssetIfDirty(plan);
                    }
                    result.note = "Recorded review requires revalidation.";
                }
                else result.note = "Recorded review retained.";
                return;
            }
            if (result.steps.Count == 0 || result.selected == null)
            {
                result.note = "MissingSource. " + string.Join(" | ", result.issues);
                return;
            }

            var recipe = GetRecipe(level.level);
            if (!recipe && File.Exists(RecipePath(level.level)) || !plan && File.Exists(PlanPath(level.level)))
            {
                result.note = "Existing serialized asset cannot be loaded. Repair its script reference before generation.";
                return;
            }
            if (plan && (plan.PayloadWasEdited || !plan.HasGeneratedPayload && plan.Steps.Count > 0 &&
                !(level.level == 1 && !IsManual(recipe, result.sources) && Pairs(plan.Steps).SetEquals(Pairs(result.steps)))))
            {
                result.note = "Generated plan has unrecognized edits. Review the existing asset before replacing it.";
                return;
            }

            if (!IsManual(recipe, result.sources))
            {
                if (!recipe)
                {
                    recipe = ScriptableObject.CreateInstance<SparkAutoDrawRecipe>();
                    AssetDatabase.CreateAsset(recipe, RecipePath(level.level));
                }
                if (recipe.generatedDigest == null || recipe.layoutPrefab != level.prefab ||
                    recipe.authoringEvidence != result.selected.path ||
                    SparkAutoDrawDigest.Actions(recipe.steps) != SparkAutoDrawDigest.Actions(result.steps))
                {
                    recipe.levelNumber = level.level;
                    recipe.layoutName = level.layout.name;
                    recipe.layoutPrefab = level.prefab;
                    recipe.authoringEvidence = result.selected.path;
                    recipe.steps = result.steps;
                    recipe.generatedDigest = RecipeDigest(recipe);
                    EditorUtility.SetDirty(recipe);
                }
            }
            if (!plan)
            {
                plan = ScriptableObject.CreateInstance<SparkAutoDrawPlan>();
                AssetDatabase.CreateAsset(plan, PlanPath(level.level));
            }
            if (plan.SourceRevision != result.revision || plan.State != result.state)
            {
                plan.EditorAssign(level.definition, level.layout, result.revision,
                    AssetDatabase.AssetPathToGUID(RecipePath(level.level)), result.steps, result.state);
                EditorUtility.SetDirty(plan);
            }
            result.note = result.state + (result.issues.Count == 0 ? ". Explicit review required." : ". " + result.issues[0]);
        }

        internal static string Approve(Assessment result, string reviewer)
        {
            var level = result.candidate;
            if (level.level == 20) return "Level 20 is protected.";
            if (string.IsNullOrWhiteSpace(reviewer)) return "Enter the accountable reviewer.";
            var plan = GetPlan(level.level);
            if (!plan || plan.HasRecordedReview || result.state != SparkAutoDrawPlanState.Draft || plan.PayloadWasEdited ||
                plan.SourceRevision != result.revision || result.native == null)
                return "Generate and review the current validated draft before approval.";
            if (SparkAutoDrawCampaign.RequiresDedicatedVerification(result) && !SparkAutoDrawCampaign.PassedDedicatedVerification(result))
                return "This Factory revision requires a full passing native replay with unchanged player checkpoints.";
            if (result.native.kelvinProcedure && !SparkAutoDrawFactoryReports.KelvinPassed(result))
                return "The reviewed Kelvin revision requires a passing original-hand Factory replay.";
            if (!string.IsNullOrEmpty(result.native.completionSupplyId) && !SparkV32CampaignAudit.HasVerifiedCommissioning(result))
                return "Review-bound power commissioning requires an exact passing native replay with official objectives and unchanged checkpoints.";
            if (result.sources.Any(source => source.nativeApproved))
                return "The existing native approval remains the execution authority for this level.";
            string engineeringRevision = EngineeringRevision(result);
            if (string.IsNullOrEmpty(engineeringRevision)) return "One or more authored engineering inputs could not be fingerprinted.";
            if (!EditorUtility.DisplayDialog("Approve the reviewed Factory revision?",
                $"Level {level.level}\nReviewer {reviewer.Trim()}\nRevision {result.revision}\nActions {result.steps.Count}",
                "Approve exact revision", "Cancel")) return "Review cancelled.";

            var execution = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
            execution.name = "Factory Native Execution";
            execution.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            execution.LoadDraft(result.native);
            string evidence = result.selected.evidence ?? result.selected.path;
            if (!execution.TryApprove(reviewer, evidence, out string error) ||
                !execution.ReviewAuthoredRevision(level.definition, level.layout, out error))
            {
                UnityEngine.Object.DestroyImmediate(execution);
                return error;
            }
            AssetDatabase.AddObjectToAsset(execution, plan);
            plan.EditorApprove(reviewer, execution, engineeringRevision);
            EditorUtility.SetDirty(plan);
            AssetDatabase.SaveAssetIfDirty(plan);
            return "Exact Factory revision approved.";
        }

        internal static string Revoke(int level)
        {
            var plan = GetPlan(level);
            if (level == 20 || !plan || !plan.HasRecordedReview) return "No revocable Factory review.";
            if (!EditorUtility.DisplayDialog("Revoke Factory review?", $"Revoke the recorded Factory approval for Level {level}?",
                    "Revoke review", "Cancel")) return "Review retained.";
            var execution = plan.EditorRevoke();
            EditorUtility.SetDirty(plan);
            if (execution && AssetDatabase.IsSubAsset(execution) && AssetDatabase.GetAssetPath(execution) == AssetDatabase.GetAssetPath(plan))
                UnityEngine.Object.DestroyImmediate(execution, true);
            AssetDatabase.SaveAssetIfDirty(plan);
            return "Factory review revoked.";
        }

        internal static void GenerateAll() => Run(persist: true);
        internal static void ExportCsv() => Run(persist: false);

        private static void Run(bool persist)
        {
            var levels = Discover();
            var discovery = new SparkAutoDrawSourceDiscovery();
            var results = new List<Assessment>();
            Directory.CreateDirectory(ReportFolder);
            try
            {
                foreach (var level in levels)
                {
                    if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar(
                        "Auto Draw Factory", $"Assessing Level {level.level} ({results.Count}/{levels.Count})",
                        results.Count / (float)levels.Count))
                        break;

                    var result = Assess(level, discovery);
                    if (persist) Persist(result);
                    results.Add(result);
                    if (persist && results.Count % 20 == 0)
                    {
                        AssetDatabase.SaveAssets();
                        File.AppendAllText(ReportFolder + "/Batch_Checkpoints.csv",
                            $"{DateTime.UtcNow:O},{level.level},{results.Count},{results.Count(item => item.steps.Count > 0)}\n");
                        SparkAutoDrawFactoryReports.Write(results, levels.Count, partial: results.Count != levels.Count);
                    }
                }
                if (persist && results.Count > 0) AssetDatabase.SaveAssets();
                SparkAutoDrawFactoryReports.Write(results, levels.Count, partial: results.Count != levels.Count);
            }
            finally
            {
                if (!Application.isBatchMode) EditorUtility.ClearProgressBar();
            }
            Debug.Log($"[Auto Draw Factory] Discovered {levels.Count} campaign levels. Reconciled {results.Count(item => item.steps.Count > 0)} nonempty procedures.");
        }
    }
}
#endif
