using System;
using System.Collections.Generic;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    [CreateAssetMenu(fileName = "SparkAutoDrawPlan", menuName = "Project Spark/SUPER AI/Auto Draw Generated Plan")]
    public sealed class SparkAutoDrawPlan : ScriptableObject
    {
        [SerializeField] private int levelNumber;
        [SerializeField] private string layoutName;
        [SerializeField] private string sourceRevision;
        [SerializeField] private string reviewedRevision;
        [SerializeField] private string reviewedEngineeringRevision;
        [SerializeField] private string authoredSourceGuid;
        [SerializeField] private SparkAutoDrawPlanState state;
        [SerializeField] private List<SparkAutoDrawStep> steps = new();
        [SerializeField] private SparkLevelDefinition definition;
        [SerializeField] private SparkLevelLayout layout;
        [SerializeField] private string graphDigest;
        [SerializeField] private string reviewer;
        [SerializeField] private bool requiresRevalidation;
        [SerializeField] private SparkNativeWiringPlan nativeExecution;

        public int LevelNumber => levelNumber;
        public string LayoutName => layoutName;
        public string SourceRevision => sourceRevision;
        public string ReviewedRevision => reviewedRevision;
        public string AuthoredSourceGuid => authoredSourceGuid;
        public SparkAutoDrawPlanState State => requiresRevalidation ? SparkAutoDrawPlanState.Invalidated : state;
        public IReadOnlyList<SparkAutoDrawStep> Steps => steps;
        public bool HasRecordedReview => !string.IsNullOrEmpty(reviewedRevision) ||
            state == SparkAutoDrawPlanState.Reviewed || state == SparkAutoDrawPlanState.Approved;
        public bool IsApproved => state == SparkAutoDrawPlanState.Approved && !requiresRevalidation &&
            nativeExecution && nativeExecution.IsApproved && !string.IsNullOrEmpty(reviewer) &&
            !string.IsNullOrEmpty(sourceRevision) && sourceRevision == reviewedRevision &&
            steps is { Count: > 0 } && graphDigest == SparkAutoDrawDigest.Actions(steps);

        // Whiteboard reference only: exact source identity, never grants execution.
        public bool MatchesTeachingSource(SparkLevelDefinition activeDefinition, SparkLevelLayout source)
        {
            return activeDefinition && source && activeDefinition == definition && source == layout &&
                source.LevelDefinition == activeDefinition && LevelNumber == activeDefinition.LevelNumber;
        }

        internal bool TryGetExecution(SparkLevelDefinition activeDefinition, SparkLevelLayout source,
            out SparkNativeWiringPlan execution, out string reason)
        {
            execution = null;
            reason = "Factory approval or its exact authored layout identity is unavailable.";
            if (!IsApproved || activeDefinition != definition || source != layout ||
                !source || source.LevelDefinition != activeDefinition)
                return false;
            if (!nativeExecution.MatchesReviewedLayout(activeDefinition, source, out reason)) return false;
#if UNITY_EDITOR
            if (!nativeExecution.ValidateStoredAuthoredRevision(out reason)) return false;
#endif
            execution = nativeExecution;
            return true;
        }

#if UNITY_EDITOR
        internal bool MatchesAuthoredRevision(string raw, Func<string> engineeringRevision) => !string.IsNullOrEmpty(reviewedEngineeringRevision)
            ? reviewedEngineeringRevision == engineeringRevision()
            : SourceRevision == raw;

        public bool HasGeneratedPayload => !string.IsNullOrEmpty(graphDigest);
        public bool PayloadWasEdited => HasGeneratedPayload && graphDigest != SparkAutoDrawDigest.Actions(steps);

        public void EditorAssign(SparkLevelDefinition sourceDefinition, SparkLevelLayout sourceLayout, string hash,
            string sourceGuid, List<SparkAutoDrawStep> generated, SparkAutoDrawPlanState nextState)
        {
            if (HasRecordedReview) throw new InvalidOperationException("Revoke the existing review first.");
            definition = sourceDefinition;
            layout = sourceLayout;
            levelNumber = definition.LevelNumber;
            layoutName = layout.name;
            sourceRevision = hash;
            authoredSourceGuid = sourceGuid;
            steps = generated;
            graphDigest = SparkAutoDrawDigest.Actions(steps);
            state = nextState;
        }

        public void EditorApprove(string approvedBy, SparkNativeWiringPlan execution, string engineeringRevision = null)
        {
            if (state != SparkAutoDrawPlanState.Draft || steps == null || steps.Count == 0 ||
                PayloadWasEdited || string.IsNullOrWhiteSpace(approvedBy) || !execution ||
                !execution.MatchesReviewedLayout(definition, layout, out _))
                throw new InvalidOperationException("A validated nonempty draft and exact native execution are required.");
            nativeExecution = execution;
            reviewer = approvedBy.Trim();
            reviewedRevision = sourceRevision;
            reviewedEngineeringRevision = engineeringRevision;
            requiresRevalidation = false;
            state = SparkAutoDrawPlanState.Approved;
        }

        public void EditorMarkStale() => requiresRevalidation = true;

        public SparkNativeWiringPlan EditorRevoke()
        {
            var execution = nativeExecution;
            nativeExecution = null;
            reviewedRevision = null;
            reviewedEngineeringRevision = null;
            reviewer = null;
            requiresRevalidation = false;
            state = SparkAutoDrawPlanState.Draft;
            return execution;
        }
#endif
    }
}
