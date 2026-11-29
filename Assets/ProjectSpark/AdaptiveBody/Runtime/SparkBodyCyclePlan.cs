using System;
using UnityEngine;

namespace ProjectSpark.AdaptiveBody
{
    /// <summary>Serializable, evidence-bearing plan. A successful plan is NOT authorization to operate a tool.</summary>
    [Serializable]
    public sealed class SparkBodyCyclePlan
    {
        public enum Result { Unchecked, Feasible, MissingBinding, NoClearPath, Unreachable, LeadTooShort, InvalidGeometry }
        public Result result = Result.Unchecked;
        public string explanation;
        public string actionId;
        public Vector3 handHome, contact, approach, exit, elbowHome;
        public float requiredLead, authoredLeadLimit, requiredReach, armReachLimit;
        public bool Valid => result == Result.Feasible;
    }
}
