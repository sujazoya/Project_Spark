#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectSpark.AdaptiveUI.Editor
{
    /// <summary>Editor-only dry run. A planned batch never contains an ancestor/descendant pair.</summary>
    public static class SparkAdaptiveSelectionPlanner
    {
        public enum NestedPolicy { SmartRecommended, PreferOuter, PreferInner }

        public sealed class Decision
        {
            public RectTransform Target { get; }
            public string Path { get; }
            public string Reason { get; }
            public bool WillBake { get; }
            public Decision(RectTransform target,string path,bool willBake,string reason)
            {Target=target;Path=path;WillBake=willBake;Reason=reason;}
        }

        public sealed class Plan
        {
            public readonly List<RectTransform> Roots=new List<RectTransform>();
            public readonly List<Decision> Decisions=new List<Decision>();
            public int SkippedCount=>Decisions.Count-Roots.Count;
            public int RequestedCount=>Decisions.Count;
        }

        public static string Hierarchy(Transform t)
        {
            if(!t)return "(missing object)";
            string s=t.name;
            while(t.parent){t=t.parent;s=t.name+"/"+s;}
            return s;
        }

        private static int Depth(Transform t)
        {
            int depth=0;while(t.parent){depth++;t=t.parent;}return depth;
        }

        // The sibling-index path breaks duplicate-name ties without relying on selection order.
        private static string SiblingPath(Transform t)
        {
            string s="";
            while(t){s=t.GetSiblingIndex().ToString("D8")+"/"+s;t=t.parent;}
            return s;
        }

        public static bool Related(RectTransform a,RectTransform b)
            =>a&&b&&a!=b&&(a.IsChildOf(b)||b.IsChildOf(a));

        public static Plan Build(IEnumerable<RectTransform> requested,NestedPolicy policy=NestedPolicy.SmartRecommended,
            bool requireEditableContext=true)
        {
            var plan=new Plan();
            if(requested==null)return plan;
            var candidates=new List<RectTransform>();
            var seen=new HashSet<int>();
            bool missingRecorded=false;
            var stage=requireEditableContext?PrefabStageUtility.GetCurrentPrefabStage():null;
            // Re-inspect every checked root, never trust a stale status from the last scan.
            foreach(var root in requested)
            {
                if(!root)
                {
                    if(!missingRecorded){plan.Decisions.Add(new Decision(null,"(missing object)",false,"Object removed; rescan."));missingRecorded=true;}
                    continue;
                }
                if(!seen.Add(root.GetInstanceID()))continue;
                string path=Hierarchy(root);
                if(EditorUtility.IsPersistent(root))
                {plan.Decisions.Add(new Decision(root,path,false,"Prefab asset: open Prefab Mode or select its scene instance."));continue;}
                if(requireEditableContext&&(!root.gameObject.scene.IsValid()||!root.gameObject.scene.isLoaded||
                    (stage!=null&&root.gameObject.scene!=stage.scene)))
                {plan.Decisions.Add(new Decision(root,path,false,"Outside the current editable scene/Prefab Stage."));continue;}
                string status=SparkAdaptiveBaker.Inspect(root);
                if(status!="Ready")
                {plan.Decisions.Add(new Decision(root,path,false,status));continue;}
                candidates.Add(root);
            }
            // Smart: native/recognized functional roots outrank generic visual containers; equal scores
            // favor outer roots. Outer/Inner are explicit overrides, never bypass structural exclusions.
            IOrderedEnumerable<RectTransform> ordered;
            if(policy==NestedPolicy.PreferInner)
                ordered=candidates.OrderByDescending(r=>Depth(r)).ThenByDescending(r=>SparkAdaptiveBaker.RecommendationRank(r));
            else if(policy==NestedPolicy.PreferOuter)
                ordered=candidates.OrderBy(r=>Depth(r)).ThenByDescending(r=>SparkAdaptiveBaker.RecommendationRank(r));
            else
                ordered=candidates.OrderByDescending(r=>SparkAdaptiveBaker.RecommendationRank(r)).ThenBy(r=>Depth(r));
            // Stable scene/hierarchy tie-breakers independent of checkbox order.
            var ranked=ordered
                .ThenBy(r=>r.gameObject.scene.path,StringComparer.Ordinal)
                .ThenBy(r=>Hierarchy(r),StringComparer.Ordinal)
                .ThenBy(r=>SiblingPath(r),StringComparer.Ordinal)
                .ThenBy(r=>r.GetInstanceID());
            foreach(var root in ranked)
            {
                var conflict=plan.Roots.FirstOrDefault(kept=>Related(kept,root));
                if(conflict)
                {
                    string relationship=root.IsChildOf(conflict)?"inner of":"outer of";
                    plan.Decisions.Add(new Decision(root,Hierarchy(root),false,
                        "Nested: "+relationship+" retained "+Hierarchy(conflict)));
                    continue;
                }
                plan.Roots.Add(root);
                string why=SparkAdaptiveBaker.RecommendationRank(root)>0?"Recommended functional root":"Reviewed generic visual root";
                plan.Decisions.Add(new Decision(root,Hierarchy(root),true,why));
            }
            return plan;
        }
    }
}
#endif
