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
}
