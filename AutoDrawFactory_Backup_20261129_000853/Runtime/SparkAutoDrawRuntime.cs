using System;
using System.Collections;
using System.Collections.Generic;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectSpark.AutoDrawFactory
{
    /// <summary>
    /// Optional command bridge; delegates native wiring to SparkNativeWireDirector, and other
    /// actions ONLY to a registered adapter implementing ISparkAutoDrawNativeActionAdapter.
    /// Never sets electrical/board/objective completion directly. Does not replace v14 authority.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkAutoDrawRuntime : MonoBehaviour
    {
        private SparkProExecutive executive;
        private SparkEngineeringControlHub hub;
        private SparkNativeWireDirector director;
        private Coroutine job;
        private bool cancelled;
        private bool paused;
        private Transform activeRoot;
        private SparkCircuitSystem activeCircuit;
        private SparkAutoDrawPlan activePlan;
        private ISparkAutoDrawNativeActionAdapter activeAdapter;
        private int completed;
        private int total;
        private string status = "Idle";
        private const float ActionTimeout = 240f;

        public string Status => status + " (" + completed + "/" + total + ")";
        public bool IsExecuting => job != null;
        private void Awake() => Bind();
        private void Bind()
        {
            if (!executive) executive = GetComponent<SparkProExecutive>();
            if (!hub) hub = GetComponent<SparkEngineeringControlHub>();
            if (!director) director = GetComponent<SparkNativeWireDirector>();
        }
        private void OnEnable() { SceneManager.activeSceneChanged += OnSceneChanged; }
        private void OnDisable() { SceneManager.activeSceneChanged -= OnSceneChanged; Cancel("Auto Draw disabled"); }
        private void OnDestroy() { Cancel("Auto Draw destroyed"); }
        private void OnSceneChanged(Scene oldScene, Scene newScene) => Cancel("Active scene changed; native tool ownership released");

        public void Cancel(string reason = "Player cancelled")
        {
            bool ownedAnAction = job != null || activeRoot != null || activeAdapter != null;
            cancelled = true;
            if (job != null) { StopCoroutine(job); job = null; }
            if (activeAdapter != null) { activeAdapter.CancelUncommitted(); activeAdapter = null; }
            if (ownedAnAction && director && director.IsBusy) director.Cancel();
            activeRoot = null;
            activeCircuit = null;
            activePlan = null;
            paused = false;
            status = reason + "; previously verified native commits retained";
        }
        private bool Context(out SparkAILevelContext ctx, out string reason, bool during)
        {
            Bind();
            ctx = default;
            reason = null;
            if (!executive || !hub || !director || !executive.ActiveLevelManager)
            { reason = "Missing Spark Executive, Engineering Control, native Wire Director, or active level."; return false; }
            if (executive.ExamMode)
            { reason = "Independent exam mode forbids construction automation."; return false; }
            if (hub.Mode != SparkEngineeringControlHub.OperatingMode.Auto)
            { reason = "Enable the existing Engineering Control Auto mode first."; return false; }
            if (hub.IsExecuting)
            { reason = "The existing Engineering Control executor already owns native tools."; return false; }
            if (!during && director.IsBusy)
            { reason = "Native player Wire Tool is busy."; return false; }
            ctx = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            if (!ctx.Definition || !ctx.Layout || !ctx.Layout.SceneBindings || !executive.ActiveLevelManager.CircuitSystem ||
                !ctx.Layout.gameObject.activeInHierarchy)
            { reason = "Current authored level, layout, bindings or circuit are unavailable."; return false; }
            if (executive.ActiveLevelManager.IsFailed)
            { reason = "Official evaluator reports a failed level."; return false; }
            if (during && (!activeRoot || ctx.Layout.transform != activeRoot ||
                           activeCircuit != executive.ActiveLevelManager.CircuitSystem ||
                           !activePlan || !activePlan.IsApproved ||
                           activePlan.LevelNumber != ctx.Definition.LevelNumber))
            { reason = "Active level, layout, circuit or reviewed plan changed."; return false; }
            return true;
        }
        private static string LayoutKey(string s) => (s ?? "").Replace("(Clone)", "").Trim();
        private bool Select(SparkAILevelContext ctx, out SparkAutoDrawPlan plan, out string reason)
        {
            plan = null;
            reason = "No unique, review-approved Auto Draw Factory plan matches this level/layout.";
            foreach (var candidate in Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory"))
            {
                if (!candidate || !candidate.IsApproved || candidate.LevelNumber != ctx.Definition.LevelNumber ||
                    !string.Equals(candidate.LayoutName, LayoutKey(ctx.Layout.name), StringComparison.Ordinal)) continue;
                if (plan) { plan = null; reason = "More than one reviewed Factory plan matches this layout."; return false; }
                plan = candidate;
            }
            if (!plan || plan.Steps.Count == 0) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var step in plan.Steps)
            {
                if (step == null || string.IsNullOrWhiteSpace(step.id) || !seen.Add(step.id) || string.IsNullOrWhiteSpace(step.evidence))
                { reason = "Reviewed actions contain missing/duplicate identifiers or missing evidence."; return false; }
                if (step.action == SparkAutoDrawActionKind.NativeWire &&
                    (string.IsNullOrWhiteSpace(step.fromId) || string.IsNullOrWhiteSpace(step.toId) ||
                     !ctx.Layout.SceneBindings.IsTerminalIdDeclared(step.fromId) ||
                     !ctx.Layout.SceneBindings.IsTerminalIdDeclared(step.toId)))
                { reason = "An authored native wire uses an undeclared stable terminal ID."; return false; }
            }
            reason = null;
            return true;
        }
        private bool PowerOff(SparkAILevelContext ctx)
        {
            // Applies to electrical wire insertion; power configuration/diagnosis is adapter-defined.
            var supplies = ctx.Layout.GetComponentsInChildren<SparkPowerSupply>(true);
            foreach (var supply in supplies) if (supply && supply.IsOutputActive) return false;
            return true;
        }
        private static bool LegacyPlanOwnsLevel(SparkAILevelContext ctx)
        {
            foreach (SparkNativeWiringPlan legacy in Resources.LoadAll<SparkNativeWiringPlan>("SparkNativeWirePlans"))
                if (legacy && legacy.IsApproved && legacy.LevelNumber == ctx.Definition.LevelNumber &&
                    string.Equals(legacy.LayoutName, LayoutKey(ctx.Layout.name), StringComparison.Ordinal))
                    return true;
            return false;
        }
        private bool HasMatchingFactoryPlan()
        {
            Bind();
            if (!executive || !executive.ActiveLevelManager) return false;
            SparkAILevelContext ctx = SparkAILevelContext.Capture(executive.ActiveLevelManager);
            if (!ctx.Definition || !ctx.Layout || ctx.Definition.LevelNumber == 20 || LegacyPlanOwnsLevel(ctx)) return false;
            SparkAutoDrawPlan found = null;
            foreach (SparkAutoDrawPlan item in Resources.LoadAll<SparkAutoDrawPlan>("SparkAutoDrawFactory"))
            {
                if (!item || !item.IsApproved || item.LevelNumber != ctx.Definition.LevelNumber ||
                    !string.Equals(item.LayoutName, LayoutKey(ctx.Layout.name), StringComparison.Ordinal)) continue;
                if (found) return false;
                found = item;
            }
            return found;
        }
        public string StartApproved()
        {
            if (job != null) return "Auto Draw is already executing.";
            if (!Context(out var ctx, out string reason, false)) return reason;
            if (LegacyPlanOwnsLevel(ctx)) return "Existing approved Engineering Control plan owns this level; Factory will not replace it.";
            if (!Select(ctx, out var plan, out reason)) return reason;
            // No takeover of Level 20; its original v14 approved plan remains authoritative.
            if (ctx.Definition.LevelNumber == 20) return "Level 20 is protected. Use the existing Engineering Control plan.";
            activeRoot = ctx.Layout.transform;
            activeCircuit = executive.ActiveLevelManager.CircuitSystem;
            activePlan = plan;
            total = plan.Steps.Count;
            completed = 0;
            cancelled = false;
            paused = false;
            status = "Executing reviewed plan for Level " + plan.LevelNumber;
            job = StartCoroutine(Execute(plan));
            return status;
        }
        private ISparkAutoDrawNativeActionAdapter FindAdapter(SparkAutoDrawActionKind kind)
        {
            var behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            ISparkAutoDrawNativeActionAdapter match = null;
            foreach (var b in behaviours)
            {
                var candidate = b as ISparkAutoDrawNativeActionAdapter;
                if (candidate == null || !candidate.Supports(kind)) continue;
                if (match != null) return null; // ambiguous ownership: fail closed
                match = candidate;
            }
            return match;
        }
        private IEnumerator Execute(SparkAutoDrawPlan plan)
        {
            yield return null;
            string outcome = "All authorized actions verified; official evaluator determines level completion.";
            var verified = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < plan.Steps.Count; i++)
            {
                SparkAutoDrawStep step = plan.Steps[i];
                while (paused && !cancelled)
                {
                    if (!Context(out _, out string pauseIssue, true)) { outcome = pauseIssue; goto Done; }
                    yield return null;
                }
                if (cancelled) { outcome = "Cancelled by player."; break; }
                if (!Context(out var ctx, out string issue, true)) { outcome = issue; break; }
                if (!DependenciesSatisfied(step, verified, out issue)) { outcome = issue; break; }
                status = "Action " + (i + 1) + "/" + total + ": " + step.id + " (" + step.action + ")";
                float deadline = Time.realtimeSinceStartup + ActionTimeout;
                if (step.action == SparkAutoDrawActionKind.NativeWire)
                {
                    if (!PowerOff(ctx)) { outcome = "Power must be OFF before wiring: " + step.id; break; }
                    if (!ctx.Layout.SceneBindings.TryGetTerminal(step.fromId, out SparkTerminal a) || !a ||
                        !ctx.Layout.SceneBindings.TryGetTerminal(step.toId, out SparkTerminal b) || !b || a == b ||
                        !a.transform.IsChildOf(ctx.Layout.transform) || !b.transform.IsChildOf(ctx.Layout.transform) ||
                        (a.Owner && a.Owner == b.Owner))
                    { outcome = "Live authored terminal binding unavailable: " + step.id; break; }
                    if (!activeCircuit.HasConnectionBetween(a, b))
                    {
                        if (!director.TryStartApprovedStep(step.fromId, step.toId, out string why))
                        { outcome = "Player Wire Tool rejected " + step.id + ": " + why; break; }
                        while (director && director.IsBusy && !cancelled && Time.realtimeSinceStartup < deadline)
                        {
                            if (!Context(out _, out issue, true)) break;
                            yield return null;
                        }
                        if (cancelled) { outcome = "Cancelled by player."; break; }
                        if (issue != null) { outcome = issue; break; }
                        if (director && director.IsBusy) { outcome = "Native Wire Tool timed out: " + step.id; break; }
                        if (!activeCircuit || !a || !b || !activeCircuit.HasConnectionBetween(a, b))
                        { outcome = "Authoritative circuit rejected: " + step.id; break; }
                    }
                }
                else
                {
                    activeAdapter = FindAdapter(step.action);
                    if (activeAdapter == null)
                    { outcome = "No unique authoritative native adapter for " + step.action + " (" + step.id + "). No synthetic completion."; break; }
                    if (!activeAdapter.TryBegin(step, ctx.Layout.transform, out string reason))
                    { outcome = "Native action rejected " + step.id + ": " + reason; break; }
                    while (activeAdapter.IsExecuting && !cancelled && Time.realtimeSinceStartup < deadline)
                    {
                        if (!Context(out _, out issue, true)) break;
                        yield return null;
                    }
                    if (cancelled) { outcome = "Cancelled by player."; break; }
                    if (issue != null) { outcome = issue; break; }
                    if (activeAdapter.IsExecuting) { outcome = "Native action timed out: " + step.id; break; }
                    if (!activeAdapter.VerifyCommitted(step, ctx.Layout.transform, out reason))
                    { outcome = "Native postcondition unverified " + step.id + ": " + reason; break; }
                    activeAdapter = null;
                }
                verified.Add(step.id);
                completed++;
                yield return new WaitForFixedUpdate();
            }
            Done:
            if (activeAdapter != null) { activeAdapter.CancelUncommitted(); activeAdapter = null; }
            if (director && director.IsBusy) director.Cancel();
            if (completed == total && executive && executive.ActiveLevelManager && executive.ActiveLevelManager.IsCompleted)
                outcome = "Approved actions and official evaluator completed.";
            status = outcome;
            job = null;
            activeRoot = null;
            activeCircuit = null;
            activePlan = null;
        }
        private static bool DependenciesSatisfied(SparkAutoDrawStep step, HashSet<string> verified, out string issue)
        {
            issue = null;
            if (string.IsNullOrWhiteSpace(step.dependsOn)) return true;
            foreach (string raw in step.dependsOn.Split(','))
            {
                string dependency = raw.Trim();
                if (dependency.Length > 0 && !verified.Contains(dependency))
                { issue = "Prerequisite " + dependency + " not verified before " + step.id; return false; }
            }
            return true;
        }
        public string Pause() { if (job == null) return "No Auto Draw job is running."; paused = true; return "Pausing after the current verified native action."; }
        public string Resume() { if (job == null) return "No Auto Draw job is running."; paused = false; return "Resumed reviewed action sequence."; }
        public static bool TryHandleFrom(SparkProExecutive caller, string question, out string answer)
        {
            answer = null;
            if (!caller || string.IsNullOrWhiteSpace(question)) return false;
            string q = question.Trim().TrimEnd('!', '.', '?').ToLowerInvariant();
            if (q.StartsWith("hey spark ")) q = q.Substring("hey spark ".Length);
            if (q.StartsWith("spark ")) q = q.Substring("spark ".Length);
            switch (q)
            {
                case "draw current level": case "auto draw": case "auto draw current level":
                case "auto draw status": case "drawing status":
                case "pause auto draw": case "resume auto draw": case "stop auto draw":
                    break;
                default: return false;
            }
            SparkAutoDrawRuntime controller = caller.GetComponent<SparkAutoDrawRuntime>();
            if (!controller) controller = caller.gameObject.AddComponent<SparkAutoDrawRuntime>();
            bool isStart = q == "draw current level" || q == "auto draw" || q == "auto draw current level";
            // Existing v21+ router keeps ownership when no unique reviewed Factory plan exists.
            // In particular this Factory NEVER hijacks existing Level 1/20/48 procedures.
            if (isStart && !controller.HasMatchingFactoryPlan()) return false;
            switch (q)
            {
                case "auto draw status": case "drawing status": answer = controller.Status; break;
                case "pause auto draw": answer = controller.Pause(); break;
                case "resume auto draw": answer = controller.Resume(); break;
                case "stop auto draw": controller.Cancel(); answer = controller.Status; break;
                default: answer = controller.StartApproved(); break;
            }
            return true;
        }
    }
}
