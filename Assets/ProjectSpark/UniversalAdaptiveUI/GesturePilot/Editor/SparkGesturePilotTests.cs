using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ProjectSpark.AdaptiveUI.GesturePilot.Editor
{
    public static class SparkGesturePilotTests
    {
        private static void Check(bool result, string label)
        {
            if (!result) throw new InvalidOperationException("[Gesture Pilot] FAIL: " + label);
            Debug.Log("[Gesture Pilot] PASS: " + label);
        }

        public static void Run()
        {
            var safe = new Rect(-500,-250,1000,500);
            Check(SparkGesturePose.ClampCenter(new Vector2(900,-900),new Vector2(100,50),safe)==new Vector2(400,-200),"Screen bounds");
            Check(Mathf.Approximately(SparkGesturePose.FitScale(new Vector2(800,600),new Rect(0,0,200,150),1,.75f,1.75f),.25f),"Small screen overrides minimum");
            Check(Mathf.Approximately(SparkGesturePose.PinchScale(1,100,150),1.5f),"Pinch spread");
            Check(Mathf.Approximately(SparkGesturePose.PinchScale(1,100,50),.5f),"Pinch inward");
            Check(Mathf.Approximately(SparkGesturePose.PinchScale(1,0,100),1),"Zero distance");
            Check(SparkGesturePose.Finite(SparkGesturePose.ClampCenter(new Vector2(float.NaN,0),Vector2.one,safe)),"Invalid center");
            var uv=SparkGesturePose.Normalize(new Vector2(240,-120),safe);
            var other=new Rect(0,0,2000,1000);
            Check(Vector2.Distance(SparkGesturePose.Normalize(SparkGesturePose.Denormalize(uv,other),other),uv)<.0001f,"Normalized layout");
            GameObject root=null;
            try
            {
                // Inactive construction prevents Selectable.OnEnable during fixture setup.
                root=new GameObject("Gesture fixture",typeof(RectTransform));
                root.SetActive(false);
                var surface=new GameObject("Body",typeof(RectTransform)); surface.transform.SetParent(root.transform,false);
                var control=new GameObject("Native button",typeof(RectTransform)); control.transform.SetParent(root.transform,false);
                control.AddComponent<Button>();
                var scroll=new GameObject("Native list",typeof(RectTransform)); scroll.transform.SetParent(root.transform,false);
                scroll.AddComponent<ScrollRect>();
                Check(SparkGestureWindow.IsNeutral(root.transform,surface.transform),"Full body accepted");
                Check(!SparkGestureWindow.IsNeutral(root.transform,control.transform),"Native button protected");
                Check(!SparkGestureWindow.IsNeutral(root.transform,scroll.transform),"Scroll viewport protected");
                Check(!SparkGestureWindow.IsNeutral(surface.transform,root.transform),"Other panel rejected");
            }
            finally { if(root) UnityEngine.Object.DestroyImmediate(root); }
            Debug.Log("[Gesture Pilot] Isolated geometry and routing fixtures completed. Play Mode and physical touch still required.");
        }
    }
}
