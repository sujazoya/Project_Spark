using System;
using System.Collections.Generic;
namespace ProjectSpark.GlobalServices.Sentinel
{
    [Serializable] public sealed class SparkSentinelEvidence
    {
        public int schema=1;
        public string sessionId, levelId, campaignId, mappingFingerprint, outcome, classification;
        public int nativeSlot=-1, catalogLevel=-1, evaluationEvents, topology=-1, solveRevision=-1, evaluatorRevision=-1, nodeCount=-1, targetCount, satisfiedCount, diagnosticTargetCount;
        public bool startObserved, mappingValid, activeMatches, nativeCompleted, currentEvaluation, solverReady, targetEvidence, electricalFault;
        public double elapsedSeconds;
        public float voltage, current, power;
        public string assistance="UNKNOWN", trust="CLIENT_DIAGNOSTIC_ONLY";
    }
    public static class SparkSentinelPolicy
    {
        public const int Capacity=64;
        public const int MaxRecordBytes=16384;
        public const double MaxElapsedSeconds=86400*7;
        public static bool CompetitiveAllowed=>false;
        public static bool NativeUploadAllowed=>false;
        public static bool OfflineLearningAllowed=>true;
        public static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        public static string Classify(SparkSentinelEvidence e)
        {
            if(e==null || e.schema!=1 || !Guid.TryParseExact(e.sessionId,"N",out _) || string.IsNullOrEmpty(e.levelId) || e.levelId.Length>128 || !Finite(e.elapsedSeconds)||e.elapsedSeconds<0||e.elapsedSeconds>MaxElapsedSeconds || !Finite(e.voltage)||!Finite(e.current)||!Finite(e.power)) return "INVALID_RECORD";
            if(e.outcome!="COMPLETED") return "NON_COMPLETION";
            if(!e.mappingValid || string.IsNullOrEmpty(e.mappingFingerprint) || string.IsNullOrEmpty(e.campaignId) || e.nativeSlot<0 || e.catalogLevel<1 || e.catalogLevel>130 || !e.activeMatches || !e.nativeCompleted) return "IDENTITY_OR_MAPPING_UNCONFIRMED";
            if(!e.startObserved) return "SESSION_START_UNOBSERVED";
            if(!e.currentEvaluation || !e.solverReady || e.topology<0 || e.solveRevision<0 || e.evaluatorRevision!=e.solveRevision || e.nodeCount<=0) return "ELECTRICAL_EVIDENCE_UNAVAILABLE";
            if(e.electricalFault) return "ELECTRICAL_FAULT_REPORTED";
            if(e.targetCount<=0 || e.targetCount>4096 || e.satisfiedCount!=e.targetCount || e.diagnosticTargetCount!=e.targetCount || !e.targetEvidence) return "TARGET_EVIDENCE_INCOMPLETE";
            return "LOCAL_CORRELATION_ONLY";
        }
        public static bool AddBounded(List<SparkSentinelEvidence> records,SparkSentinelEvidence e)
        {
            if(records==null||e==null||Classify(e)=="INVALID_RECORD") return false;
            foreach(var r in records) if(r!=null && r.sessionId==e.sessionId) return false;
            e.classification=Classify(e);
            records.Add(e);
            while(records.Count>Capacity) records.RemoveAt(0);
            return true;
        }
    }
}
