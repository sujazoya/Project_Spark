#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using ProjectSpark.AutoDrawAdvanced;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawAdvanced.Editor
{
    public sealed class SparkAutoDrawAdvancedSetup : EditorWindow
    {
        private string log = "Select the live Spark Executive or its prefab to begin.";
        private Vector2 scroll;
        [MenuItem("Project Spark/SUPER AI/Auto Draw Advanced/Open Control Setup")]
        public static void Open() { GetWindow<SparkAutoDrawAdvancedSetup>("Spark Auto Draw Advanced"); }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Advanced/Attach To Selected Spark")]
        private static void AttachMenu() { AttachSelected(true); }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SPARK AUTO DRAW | MANUAL + ASSISTED + AUTO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Additive controller only. Uses existing Engineering Control Hub and does not grant approvals. Never selects level prefabs automatically.", MessageType.Info);
            if (GUILayout.Button("1. VALIDATE SELECTED SPARK", GUILayout.Height(32))) log = ValidateSelected();
            if (GUILayout.Button("2. ATTACH TO SELECTED SPARK (UNDO SAFE)", GUILayout.Height(32))) log = AttachSelected(true);
            if (GUILayout.Button("3. CREATE READ-ONLY COVERAGE REPORT", GUILayout.Height(32))) log = ExportCoverage();
            EditorGUILayout.Space();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(log, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
        private static GameObject GetTarget()
        {
            GameObject selected = Selection.activeGameObject;
            if (!selected) return null;
            if (selected.name.IndexOf("Level20", StringComparison.OrdinalIgnoreCase) >= 0 ||
                selected.name.IndexOf("Level_020", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;
            string path = AssetDatabase.GetAssetPath(selected);
            if (!string.IsNullOrEmpty(path))
            {
                string normalized = path.Replace('\\', '/');
                if (normalized.IndexOf("/Level20/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    normalized.IndexOf("/Level_020/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    normalized.IndexOf("/Levels/", StringComparison.OrdinalIgnoreCase) >= 0)
                    return null;
            }
            return selected;
        }
        private static string ValidateSelected()
        {
            GameObject target = GetTarget();
            if (!target) return "Select Spark's Executive root GameObject or its prefab. Level prefabs are excluded.";
            var executive = target.GetComponent<SparkProExecutive>();
            var hub = target.GetComponent<SparkEngineeringControlHub>();
            var advanced = target.GetComponent<SparkAutoDrawAdvancedControl>();
            return "Target=" + target.name + "\nSpark Executive=" + (executive ? "YES" : "NO") +
                "\nEngineering Hub=" + (hub ? "YES" : "NO") +
                "\nAdvanced Control=" + (advanced ? "YES" : "NO") +
                "\nIMPORTANT: native tools and approval policy remain under existing controllers.";
        }
        private static string AttachSelected(bool confirm)
        {
            GameObject target = GetTarget();
            if (!target || !target.GetComponent<SparkProExecutive>() || !target.GetComponent<SparkEngineeringControlHub>())
                return "BLOCKED: Select a GameObject containing both SparkProExecutive and SparkEngineeringControlHub.";
            if (target.GetComponent<SparkAutoDrawAdvancedControl>()) return "Already attached: no duplicate added.";
            if (confirm && !EditorUtility.DisplayDialog("Attach Advanced Auto Draw Control?",
                "Adds only SparkAutoDrawAdvancedControl to " + target.name + ". Does not touch Level 20, authoring plans or native tools.", "Attach", "Cancel"))
                return "Cancelled by user.";
            Undo.AddComponent<SparkAutoDrawAdvancedControl>(target);
            EditorUtility.SetDirty(target);
            return "Advanced controller attached to " + target.name + ". Save prefab or scene and test Play Mode.";
        }
        private static string ExportCoverage()
        {
            string[] guids = AssetDatabase.FindAssets("t:SparkAutoDrawPlan");
            string folder = Path.Combine(Application.dataPath, "../Reports/AutoDrawAdvanced_v29");
            Directory.CreateDirectory(folder);
            string output = Path.Combine(folder, "Factory_Approved_Inventory.csv");
            using (var writer = new StreamWriter(output, false))
            {
                writer.WriteLine("AssetPath,Level,Layout,State,StepCount,Approved");
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    // SerializedProperty allows report generation without a dependency on
                    // old/new versions of the Factory runtime assembly.
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (!asset) continue;
                    SerializedObject data = new SerializedObject(asset);
                    var level = data.FindProperty("levelNumber");
                    var layout = data.FindProperty("layoutName");
                    var state = data.FindProperty("state");
                    var steps = data.FindProperty("steps");
                    var rev = data.FindProperty("sourceRevision");
                    var reviewed = data.FindProperty("reviewedRevision");
                    bool approved = state != null && steps != null && steps.arraySize > 0 &&
                                    rev != null && reviewed != null && !string.IsNullOrEmpty(rev.stringValue) &&
                                    rev.stringValue == reviewed.stringValue && state.enumValueIndex == 2;
                    writer.WriteLine(Csv(path) + "," + (level == null ? "" : level.intValue.ToString()) + "," +
                        Csv(layout == null ? "" : layout.stringValue) + "," +
                        Csv(state == null ? "Unknown" : state.enumDisplayNames[state.enumValueIndex]) + "," +
                        (steps == null ? "" : steps.arraySize.ToString()) + "," + (approved ? "Yes" : "No"));
                }
            }
            return "Wrote READ-ONLY inventory: " + output + " (" + guids.Length + " Factory plan assets). " +
                   "Approval values are for inventory only; runtime approval authority remains in the Factory.";
        }
        private static string Csv(string value) { return "\"" + (value ?? "").Replace("\"", "\"\"") + "\""; }
    }
}
#endif
