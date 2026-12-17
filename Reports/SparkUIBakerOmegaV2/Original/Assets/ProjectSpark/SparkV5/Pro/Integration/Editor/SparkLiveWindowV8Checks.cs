#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    /// <summary>Non-destructive inspection of the Spark Live adjustable UI integration.</summary>
    internal static class SparkLiveWindowV8Checks
    {
        public static void VerifyPointerOwnershipInBatch()
        {
            if (!Application.isBatchMode || Application.companyName != "Project Spark Sentinel QA")
                throw new InvalidOperationException("Run the pointer regression in the isolated Editor.");

            var root = new GameObject("Spark Live pointer test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var shell = new GameObject("Console", typeof(RectTransform)).GetComponent<RectTransform>();
                shell.SetParent(root.transform, false);
                var window = SparkLiveAdjustableWindow.AttachFloating(root, shell);
                window.PersistLayout = false;
                var positionField = typeof(SparkLiveAdjustableWindow).GetField("desiredPosition",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var sizeField = typeof(SparkLiveAdjustableWindow).GetField("desiredSize",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                positionField.SetValue(window, Vector2.zero);
                var move = CreateHandle("Move", SparkLiveWindowPointer.Mode.Move);
                var resize = CreateHandle("Resize", SparkLiveWindowPointer.Mode.Resize);
                var first = new PointerEventData(null) { pointerId = 11, delta = new Vector2(30, 0) };
                var second = new PointerEventData(null) { pointerId = 12, delta = new Vector2(70, 0) };
                var mouse = new PointerEventData(null) { pointerId = -1, delta = new Vector2(-30, 0) };

                move.OnBeginDrag(first);
                move.OnDrag(first);
                var firstPosition = Position();
                Require(firstPosition != Vector2.zero, "The owner can move the window.");
                VerifySecondaryTouch();
                move.OnEndDrag(first);
                var nextPosition = Position();
                move.OnDrag(first);
                Require(Position() == nextPosition, "The owning release ends the gesture.");

                move.OnBeginDrag(first);
                move.enabled = false;
                InvokeDisable(move);
                var initialSize = (Vector2)sizeField.GetValue(window);
                resize.OnBeginDrag(second);
                resize.OnDrag(second);
                Require((Vector2)sizeField.GetValue(window) != initialSize,
                    "Disabling the first handle lets the resize handle acquire a new gesture.");
                resize.OnEndDrag(second);
                move.enabled = true;
                move.OnBeginDrag(first);
                root.SetActive(false);
                InvokeDisable(window);
                root.SetActive(true);
                var reopenedPosition = Position();
                move.OnBeginDrag(mouse);
                move.OnDrag(mouse);
                Require(Position() != reopenedPosition, "Mouse can acquire the reopened window after an interrupted touch.");
                move.OnEndDrag(mouse);
                Debug.Log("[Spark Live pointer] PASS single owner, release, disabled handle, reopen and mouse.");

                void VerifySecondaryTouch()
                {
                    resize.OnBeginDrag(second);
                    resize.OnDrag(second);
                    Require(Position() == firstPosition, "A second finger cannot resize during a drag.");
                    move.OnDrag(second);
                    Require(Position() == firstPosition, "A second finger cannot move during a drag.");
                    resize.OnEndDrag(second);
                    move.OnDrag(first);
                    Require(Position() != firstPosition, "Only the owning finger can end the drag.");
                }

                Vector2 Position() => (Vector2)positionField.GetValue(window);

                // These components only get their normal Unity lifecycle callbacks in Play Mode.
                static void InvokeDisable(MonoBehaviour component) =>
                    component.GetType().GetMethod("OnDisable", System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic).Invoke(component, null);

                SparkLiveWindowPointer CreateHandle(string name, SparkLiveWindowPointer.Mode mode)
                {
                    var handle = new GameObject(name, typeof(RectTransform)).AddComponent<SparkLiveWindowPointer>();
                    handle.transform.SetParent(shell, false);
                    handle.Configure(window, mode, 1, 0);
                    return handle;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Debug.Log("[Spark Live pointer] PASS " + message);
        }

        [MenuItem("Project Spark/Spark V5 Pro/Spark Live Window/V8 - Verify Setup")]
        private static void Verify()
        {
            int pass = 0, warnings = 0;
            string basePath = "Assets/ProjectSpark/SparkV5/Pro/Integration/";
            string source = basePath + "SparkProLivePanel.cs";
            string adjustable = basePath + "SparkLiveAdjustableWindow.cs";
            if (AssetDatabase.LoadAssetAtPath<MonoScript>(adjustable)) pass++;
            else { warnings++; Debug.LogWarning("[Spark Live v8] Missing adjustable window script."); }
            if (AssetDatabase.LoadAssetAtPath<MonoScript>(source)) pass++;
            else { warnings++; Debug.LogWarning("[Spark Live v8] Missing Spark Live panel script."); }
            string absolute = Path.Combine(Directory.GetCurrentDirectory(), source);
            if (File.Exists(absolute))
            {
                string code = File.ReadAllText(absolute);
                if (code.Contains("SparkLiveAdjustableWindow.Attach(this, shell)")) pass++;
                else { warnings++; Debug.LogWarning("[Spark Live v8] Bind() is not connected to adjustable window."); }
                if (code.Contains("adjustableWindow.RefreshBounds()")) pass++;
                else { warnings++; Debug.LogWarning("[Spark Live v8] Original Fit() can still override layout."); }
            }
            var prefab = Resources.Load<SparkProLivePanel>("SparkProLivePanel");
            if (prefab) pass++;
            else { warnings++; Debug.LogWarning("[Spark Live v8] SparkProLivePanel resource was not found; the runtime builder may be used."); }
            Debug.Log("[Spark Live v8] Setup inspection: " + pass + "/5 checks passed; " + warnings +
                " warnings. Play Mode drag/resize/scale, safe click-through and mobile testing still required.");
        }

        [MenuItem("Project Spark/Spark V5 Pro/Spark Live Window/V8 - Reset Saved Window Layout")]
        private static void Reset()
        {
            if (!EditorUtility.DisplayDialog("Reset Spark Live layout?",
                "Delete only the Spark Live v8 window geometry and appearance settings? The panel will apply defaults when reopened.",
                "Reset", "Cancel")) return;
            string prefix = "ProjectSpark.SparkLive.Layout.v8.";
            string[] keys = { "x", "y", "width", "height", "scale", "opacity", "collapsed", "snap", "locked" };
            foreach (string key in keys) PlayerPrefs.DeleteKey(prefix + key);
            PlayerPrefs.Save();
            Debug.Log("[Spark Live v8] Saved window layout reset. Close and reopen Spark Live.");
        }
    }
}
#endif
