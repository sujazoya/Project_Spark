using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Text;
using System.IO;
using System;

internal sealed class SparkAdaptiveInputV2Window : EditorWindow
{
    const string Prefix = "SARABIX.Spark.AdaptiveInputV2.";
    [MenuItem("Tools/Project Spark/Universal Input V2/01 Device diagnostics and tuning")]
    static void Open() => GetWindow<SparkAdaptiveInputV2Window>("Spark Input V2");
    void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }
    void OnGUI()
    {
        EditorGUILayout.LabelField("SPARK UNIVERSAL INPUT V2", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Automatic Editor mouse/touch routing. Touch must be delivered by Unity Remote. Camera tuning applies at the next Play session. Android player is unchanged.", MessageType.Info);
        EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
        foreach (string key in new[]{"Zoom", "Pan", "Orbit"})
        {
            float old = EditorPrefs.GetFloat(Prefix + key, 1f);
            float next = EditorGUILayout.Slider(key, old, .25f, 3f);
            if (!Mathf.Approximately(old, next)) EditorPrefs.SetFloat(Prefix + key, next);
        }
        if (GUILayout.Button("Reset camera sensitivity")) foreach (string key in new[]{"Zoom", "Pan", "Orbit"}) EditorPrefs.DeleteKey(Prefix + key);
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Live device input", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(Snapshot(), GUILayout.MinHeight(180));
        if (GUILayout.Button("Save diagnostic snapshot"))
        {
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Reports", "SparkAdaptiveInputV2");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "Input_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".txt");
            File.WriteAllText(path, Snapshot()); Debug.Log("[SparkAdaptiveInputV2] " + path);
        }
    }
    static string Snapshot()
    {
        var b = new StringBuilder();
        b.AppendLine("Unity=" + Application.unityVersion + " Playing=" + EditorApplication.isPlaying + " Focus=" + Application.isFocused);
        b.AppendLine("Screen=" + Screen.width + "x" + Screen.height + " InputUpdate=" + InputSystem.settings.updateMode);
        foreach (var device in InputSystem.devices) b.AppendLine(device.displayName + " | " + device.layout + " | id=" + device.deviceId + " | remote=" + device.remote + " | enabled=" + device.enabled);
        var screen = Touchscreen.current;
        b.AppendLine("Current touchscreen=" + (screen == null ? "NONE" : screen.displayName));
        if (screen != null) foreach (var touch in screen.touches)
            if (touch.press.isPressed || touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Ended || touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled)
                b.AppendLine("Touch " + touch.touchId.ReadValue() + " phase=" + touch.phase.ReadValue() + " pos=" + touch.position.ReadValue());
        var mouse = Mouse.current;
        if (mouse != null) b.AppendLine("Mouse=" + mouse.position.ReadValue() + " Left=" + mouse.leftButton.isPressed + " Wheel=" + mouse.scroll.ReadValue());
        return b.ToString();
    }
}
