#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace ProjectSpark.CinematicOmega
{
    [Serializable] public sealed class OmegaV3AuthoredPlan { public bool approved; public string provenance; public OmegaWireRecipe recipe; }
    [Serializable] public sealed class OmegaV3PlanBatch { public OmegaV3AuthoredPlan[] plans; }
    public static class OmegaV3PlanLibrary
    {
        public static string Root=>Path.Combine(OmegaNativeSafety.ProjectRoot,"CinematicOmegaV3Plans");
        public static string PathFor(string id)=>Path.Combine(Root,OmegaIO.Safe(id)+"_"+OmegaIO.Hash(id)+".json");
        // Validate explicitly supplied plan provenance, revision, ordered unique edges and exact ID. No auto approval.
        public static string Validate(OmegaV3AuthoredPlan plan,string expectedRevision)
        {
            if(plan==null||!plan.approved||string.IsNullOrWhiteSpace(plan.provenance))return "Explicit approval and provenance required.";
            var r=plan.recipe;
            if(r==null||string.IsNullOrWhiteSpace(r.levelId)||string.IsNullOrWhiteSpace(expectedRevision)||r.levelRevision!=expectedRevision)return "Invalid or stale asset revision.";
            if(r.initialConnections<0||r.steps==null||r.steps.Length<1||r.steps.Length>1000)return "Invalid connection baseline or step count.";
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var s in r.steps){
                if(s==null||string.IsNullOrWhiteSpace(s.fromId)||string.IsNullOrWhiteSpace(s.toId)||s.fromId==s.toId||s.fromId.Contains("\n")||s.toId.Contains("\n"))return "Invalid wire endpoint.";
                string k=string.CompareOrdinal(s.fromId,s.toId)<0?s.fromId+"\n"+s.toId:s.toId+"\n"+s.fromId;
                if(!seen.Add(k))return "Duplicate edge.";
            }
            return null;
        }
    }
}
#endif
