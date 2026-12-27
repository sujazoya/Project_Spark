using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.AdaptiveUI.GesturePilot.Editor
{
    public static class SparkGestureCohortTests
    {
        static void Check(bool passed,string name)
        {
            if(!passed)throw new InvalidOperationException("[Gesture Cohort fixture] FAIL "+name);
            Debug.Log("[Gesture Cohort fixture] PASS "+name);
        }

        public static void Run()
        {
            GameObject root=null;
            try
            {
                root=new GameObject("Cohort fixture",typeof(RectTransform));root.SetActive(false);
                var a=new GameObject("Reviewed",typeof(RectTransform));a.transform.SetParent(root.transform,false);
                var b=new GameObject("Other",typeof(RectTransform));b.transform.SetParent(root.transform,false);
                var config=root.AddComponent<SparkGestureCohortConfig>();
                config.routes=new[]{new SparkGestureCohortConfig.Route{key="faults",reviewedVisual=(RectTransform)a.transform}};
                Check(config.Allows("faults",(RectTransform)a.transform),"Exact visual accepted");
                Check(!config.MinimizeAllowed("faults",(RectTransform)a.transform),"Minimize defaults disabled");
                Check(!config.Allows("faults",(RectTransform)b.transform),"Changed visual refused");
                Check(!config.Allows("whiteboard",(RectTransform)a.transform),"Unreviewed route refused");
                Check(SparkGestureWindow.LegacySafe((RectTransform)a.transform,true),"No prior geometry owner");
                var prior=root.AddComponent<SparkAdaptivePanel>();prior.enabled=true;
                Check(!SparkGestureWindow.LegacySafe((RectTransform)a.transform,true),"Ancestor legacy owner refused");
                var native=new GameObject("Native button",typeof(RectTransform));native.transform.SetParent(a.transform,false);
                native.AddComponent<Button>();
                Check(!SparkGestureWindow.IsNeutral(a.transform,native.transform),"Native button protected");
                var plain=new GameObject("Plain body",typeof(RectTransform));plain.transform.SetParent(a.transform,false);
                Check(SparkGestureWindow.IsNeutral(a.transform,plain.transform),"Free body accepted");
                SparkGestureWindow.NativeWillWrite((RectTransform)a.transform);
                Check(!a.GetComponent<SparkGestureWindow>(),"Native handoff never creates a gesture owner");
            }
            finally {if(root)UnityEngine.Object.DestroyImmediate(root);}
            Debug.Log("[Gesture Cohort fixture] Complete. Actual Play Mode and mobile touch tests required.");
        }
    }
}
