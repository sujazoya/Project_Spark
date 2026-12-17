using System;
using System.Collections.Generic;
using System.Reflection;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.RuntimeOmega.Editor
{
    internal static class OmegaAnnotationSelfTest
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static object Field(object target, string name) => target.GetType().GetField(name, Fields).GetValue(target);
        static void Set(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        [MenuItem("Tools/Project Spark/Runtime Omega V5/01 Run AI visual lifecycle self-test (Play Mode)")]
        static void Run()
        {
            if (!Application.isPlaying) { Debug.LogWarning("Enter Play Mode first."); return; }
            GameObject root = null;
            GameObject target = null;
            try
            {
                root = new GameObject("Omega V5 isolated test", typeof(RectTransform), typeof(Canvas));
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var draw = new GameObject("Draw", typeof(RectTransform), typeof(CanvasRenderer), typeof(SparkTeachingVectorGraphic));
                draw.transform.SetParent(root.transform, false);
                ((RectTransform)draw.transform).sizeDelta = new Vector2(800, 450);
                var renderer = draw.AddComponent<SparkWorldAnnotationRenderer>();
                var command = new SparkVisualCommand { shape = SparkVisualShape.Ring };
                var first = renderer.Add(command);
                Require(first != null, "first cue");
                var points = Field(first, "points");
                var glow = Field(first, "glowStroke");
                Require(points is Vector2[] a && a.Length == 48 && glow != null, "ring buffer");
                var second = renderer.Add(new SparkVisualCommand { shape = SparkVisualShape.Arrow });
                renderer.SetProgressBatch(new List<SparkWorldAnnotationRenderer.Annotation> { first, second, null }, .6f);
                Require(ReferenceEquals(points, Field(first,"points")) && ReferenceEquals(glow,Field(first,"glowStroke")), "buffer reuse");
                Require(Mathf.Approximately((float)Field(first,"progress"), .6f) && Mathf.Approximately((float)Field(second,"progress"), .6f), "batch progress");
                renderer.Remove(first);
                renderer.SetProgress(first, 1f);
                Require(Field(first,"owner") == null && Field(first,"command") == null, "stale cue cleared");
                var labelCommand = new SparkVisualCommand { shape = SparkVisualShape.Label, text = "first" };
                var label1 = renderer.Add(labelCommand);
                var visual = Field(label1,"label");
                renderer.Remove(label1);
                labelCommand.text = "second";
                var label2 = renderer.Add(labelCommand);
                Require(ReferenceEquals(visual, Field(label2,"label")) && !ReferenceEquals(label1,label2), "label reuse / unique handle");
                renderer.Remove(label1);
                Require(Field(label2,"owner") != null, "stale removal protected");
                target = new GameObject("Omega V5 target");
                var world = new SparkVisualCommand { shape = SparkVisualShape.Ring };
                Set(world,"worldGeometry",true);
                Set(world.from,"liveTarget",target.transform);
                var ring1 = renderer.Add(world);
                var line = Field(ring1,"worldLine");
                Require(line is LineRenderer lr && lr, "3D ring shader / creation");
                renderer.SetProgress(ring1,1f);
                Require(renderer.WorldGeometryCount == 1, "world ring visible");
                renderer.Remove(ring1);
                var ring2 = renderer.Add(world);
                Require(ReferenceEquals(line,Field(ring2,"worldLine")), "world ring reuse");
                renderer.ClearAll();
                Require(renderer.WorldGeometryCount == 0 && Field(ring2,"owner") == null && Field(label2,"owner") == null, "clear / ownership");
                Debug.Log("[SparkRuntimeOmegaV5] SELF_TEST PASS buffer reuse, batch progress, stale handles, label reuse, ring reuse, clear");
            }
            catch(Exception ex) { Debug.LogError("[SparkRuntimeOmegaV5] SELF_TEST FAIL " + ex); }
            finally { if(root) UnityEngine.Object.Destroy(root); if(target) UnityEngine.Object.Destroy(target); }
        }
    }
}
