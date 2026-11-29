using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    public enum SparkAutoDrawActionKind
    {
        NativeWire,
        PlaceComponent,
        OperateDevice,
        ConfigurePower,
        FitBoardPart,
        SolderBoardPart,
        PlateVia,
        RouteCopper,
        InstallJumper,
        Inspect,
        VerifyObjective
    }

    public enum SparkAutoDrawPlanState
    {
        NeedsEvidence,
        Draft,
        Reviewed,
        Invalidated,
        Blocked
    }

    [Serializable]
    public sealed class SparkAutoDrawStep
    {
        public string id;
        public SparkAutoDrawActionKind action = SparkAutoDrawActionKind.NativeWire;
        public string fromId;
        public string toId;
        public string targetId;
        [Tooltip("Required: authoritative authored source record, e.g. Netlist.csv#row17, not an inferred object name.")]
        public string evidence;
        [Tooltip("Comma-separated IDs of preceding steps, if required. No cycle is allowed.")]
        public string dependsOn;
    }

    [CreateAssetMenu(fileName = "SparkAutoDrawRecipe", menuName = "Project Spark/SUPER AI/Auto Draw Authoring Recipe")]
    public sealed class SparkAutoDrawRecipe : ScriptableObject
    {
        [Min(1)] public int levelNumber;
        [Tooltip("Exact level layout root/prefab name as seen by the gameplay loader. Can be assigned via the Factory dashboard.")]
        public string layoutName;
        [Tooltip("Optional actual layout prefab, used to validate authored terminal IDs in the Unity Editor.")]
        public GameObject layoutPrefab;
        [Tooltip("Authored level definition or recipe reference, not merely a path guessed from a level number.")]
        public string authoringEvidence;
        public List<SparkAutoDrawStep> steps = new List<SparkAutoDrawStep>();
    }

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
