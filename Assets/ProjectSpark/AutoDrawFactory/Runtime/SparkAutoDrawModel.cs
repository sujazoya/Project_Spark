using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    // Values 0–10 are serialized by the v22 Factory.
    public enum SparkAutoDrawActionKind
    {
        NativeWire, PlaceComponent, OperateDevice, ConfigurePower, FitBoardPart, SolderBoardPart,
        PlateVia, RouteCopper, InstallJumper, Inspect, VerifyObjective,
        RemoveWire, SelectComponent, PickUpComponent, RotateComponent, InstallResistor,
        OperateSwitch, IsolatePower, ActivatePower, MeasureVoltage, MeasureCurrent,
        MeasureResistance, MeasureContinuity, KelvinForce, KelvinSense, DiagnoseFault,
        OperateMachine, Unsupported
    }

    public enum SparkAutoDrawPlanState
    {
        NeedsEvidence, Draft, Reviewed, Invalidated, Blocked,
        MissingSource, Imported, NeedsReview, Approved, PlayModePassed
    }

    [Serializable]
    public sealed class SparkAutoDrawStep
    {
        public string id;
        public SparkAutoDrawActionKind action;
        public string fromId;
        public string toId;
        public string targetId;
        public string evidence;
        public string dependsOn;
        public int levelNumber;
        public string layoutRevision;
        public string nativeTool;
        public string parameters;
        public string preconditions;
        public string safety;
        public string postconditions;
        public string verification;
        public string retryPolicy;
        public string failureDiagnostics;
        public string blockedReason;
    }

    public static class SparkAutoDrawDigest
    {
        public static string Calculate(string value)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""))).Replace("-", "");
        }

        public static string Actions(IEnumerable<SparkAutoDrawStep> steps)
        {
            var data = new StringBuilder();
            if (steps != null)
                foreach (var step in steps)
                {
                    string json = step == null ? "" : JsonUtility.ToJson(step);
                    data.Append(json.Length).Append(':').Append(json);
                }
            return Calculate(data.ToString());
        }
    }
}
