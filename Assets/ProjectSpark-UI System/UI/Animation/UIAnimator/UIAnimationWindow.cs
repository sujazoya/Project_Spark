#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.UI.Animation.Editor.QuickPreview
{
    public sealed class UIAnimationWindow : EditorWindow
    {
        private UIAnimator selectedAnimator;
        private UIAnimator activeAnimator;
        private bool running, entering;
        private double started;
        private string status = "Select an active UI object with an assigned preset.";
        [MenuItem("Project Spark/UI/Animation")]
        public static void Open()
        {
            var window = GetWindow<UIAnimationWindow>();
            window.titleContent = new GUIContent("PS UI Animation");
            window.minSize = new Vector2(360f, 300f);
        }
        private void OnEnable() { EditorApplication.update += Tick; }
        private void OnDisable() { EditorApplication.update -= Tick; Stop(); }
        private void Stop()
        {
            running = false;
            if (activeAnimator != null) activeAnimator.EndEditorPreview(this);
            activeAnimator = null;
        }
        private void Begin(bool show)
        {
            Stop();
            if (selectedAnimator == null) { status = "Select a UIAnimator."; return; }
            if (!selectedAnimator.TryBeginEditorPreview(this, out status)) return;
            activeAnimator = selectedAnimator; entering = show; started = EditorApplication.timeSinceStartup; running = true;
            status = "Preview active. Stop restores the original pose.";
            Tick();
        }
        private void Tick()
        {
            if (!running) return;
            if (activeAnimator == null) { Stop(); status = "Target removed."; Repaint(); return; }
            float t = Mathf.Clamp01((float)(EditorApplication.timeSinceStartup - started) / activeAnimator.EditorPreviewDuration(this));
            if (!activeAnimator.TrySampleEditorPreview(this, t, entering, out string reason)) { Stop(); status = reason; }
            else if (t >= 1f) { running = false; status = "Preview finished. RESET or KILL restores the original pose."; }
            Repaint(); SceneView.RepaintAll();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("PROJECT SPARK", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("UI ANIMATION TOOLKIT", EditorStyles.miniLabel);
            var next = (UIAnimator)EditorGUILayout.ObjectField("Animator", selectedAnimator, typeof(UIAnimator), true);
            if (next != selectedAnimator) { Stop(); selectedAnimator = next; }
            using (new EditorGUI.DisabledScope(selectedAnimator == null || EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("SHOW", GUILayout.Height(30))) Begin(true);
                if (GUILayout.Button("HIDE", GUILayout.Height(30))) Begin(false);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("RESET")) { Stop(); status = "Preview restored."; }
                if (GUILayout.Button("KILL")) { Stop(); status = "Preview stopped and restored."; }
            }
            EditorGUILayout.HelpBox(status, MessageType.Info);
            EditorGUILayout.HelpBox("Edit Mode preview only. No DOTween runtime calls. Do not edit the target while previewing.", MessageType.None);
        }
    }
}
#endif
