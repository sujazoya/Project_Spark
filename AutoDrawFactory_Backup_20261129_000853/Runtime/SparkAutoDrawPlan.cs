using System;
using System.Collections.Generic;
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
        [SerializeField] private string authoredSourceGuid;
        [SerializeField] private SparkAutoDrawPlanState state;
        [SerializeField] private List<SparkAutoDrawStep> steps = new List<SparkAutoDrawStep>();

        public int LevelNumber => levelNumber;
        public string LayoutName => layoutName;
        public string SourceRevision => sourceRevision;
        public string ReviewedRevision => reviewedRevision;
        public string AuthoredSourceGuid => authoredSourceGuid;
        public SparkAutoDrawPlanState State => state;
        public IReadOnlyList<SparkAutoDrawStep> Steps => steps;
        public bool IsApproved => state == SparkAutoDrawPlanState.Reviewed &&
                                  !string.IsNullOrEmpty(sourceRevision) &&
                                  string.Equals(sourceRevision, reviewedRevision, StringComparison.Ordinal);

#if UNITY_EDITOR
        public void EditorAssign(int level, string layout, string hash, string sourceGuid,
            List<SparkAutoDrawStep> generated, SparkAutoDrawPlanState nextState)
        {
            levelNumber = level;
            layoutName = layout;
            sourceRevision = hash;
            authoredSourceGuid = sourceGuid;
            steps = generated;
            reviewedRevision = null;
            state = nextState;
        }
        public void EditorApprove()
        {
            if (state != SparkAutoDrawPlanState.Draft || steps == null || steps.Count == 0)
                throw new InvalidOperationException("Only validated nonempty drafts can be reviewed.");
            reviewedRevision = sourceRevision;
            state = SparkAutoDrawPlanState.Reviewed;
        }
        public void EditorInvalidate()
        {
            state = SparkAutoDrawPlanState.Invalidated;
            reviewedRevision = null;
        }
#endif
    }
}
