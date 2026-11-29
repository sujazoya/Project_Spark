#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using ProjectSpark.UnifiedEngineering;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.UnifiedEngineering.Editor
{
    public sealed class SparkUnifiedEngineeringSetup : EditorWindow
    {
        private Vector2 scroll;
        private string audit = "Run Audit first. Select the existing Spark Executive instance or prefab root to attach v30.";
        private const string Menu = "Project Spark/SUPER AI/Unified Engineering v30/";
        [MenuItem(Menu + "Open Setup and Audit")]
        private static void Open() { GetWindow<SparkUnifiedEngineeringSetup>("Unified Engineering v30").Show(); }
        [MenuItem(Menu + "Audit Project Integration")]
        private static void AuditMenu() { Open(); GetWindow<SparkUnifiedEngineeringSetup>().Audit(); }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Additive coordinator only. Never creates construction plans, changes approvals, edits Level 20 or replaces Spark's native executor.", MessageType.Info);
            if (GUILayout.Button("1 - AUDIT EXISTING SYSTEMS", GUILayout.Height(36))) Audit();
            if (GUILayout.Button("2 - ATTACH TO SELECTED SPARK (UNDOABLE)", GUILayout.Height(36))) AttachSelected();
            if (GUILayout.Button("3 - EXPORT INTEGRATION REPORT", GUILayout.Height(30))) ExportReport();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(audit, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
        private static bool HasType(string fullname)
        {
            System.Reflection.Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
                if (assemblies[i].GetType(fullname, false) != null) return true;
            return false;
        }
        private void Audit()
        {
            string[] source = new [] {
                "ProjectSpark.SparkV5.Pro.SparkProExecutive",
                "ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub",
                "ProjectSpark.SparkV5.Pro.SparkNativeWireDirector",
                "ProjectSpark.AutoDrawFactory.SparkAutoDrawRuntime",
                "ProjectSpark.AutoDrawAdvanced.SparkAutoDrawAdvancedControl",
                "ProjectSpark.AdaptiveBody.SparkAdaptiveBodyOrchestrator",
                "ProjectSpark.UnifiedEngineering.SparkUnifiedEngineeringCoordinator" };
            var lines = new List<string>();
            lines.Add("Spark Unified Engineering v30 - source/type audit (NOT a Play Mode test)");
            lines.Add("Time: " + DateTime.UtcNow.ToString("u"));
            for (int i = 0; i < source.Length; i++)
                lines.Add((HasType(source[i]) ? "FOUND " : "MISSING/OPTIONAL ") + source[i]);
            string[] guids = AssetDatabase.FindAssets("t:ScriptableObject");
            lines.Add("Project ScriptableObject assets indexed: " + guids.Length + " (not approval evidence)");
            var selected = Selection.activeGameObject;
            if (selected)
            {
                lines.Add("Selected: " + selected.name);
                var coordinator = selected.GetComponent<SparkUnifiedEngineeringCoordinator>();
                lines.Add("v30 on selection: " + (coordinator ? "yes" : "no"));
            }
            else lines.Add("No GameObject selected; choose the existing SparkProExecutive GameObject.");
            lines.Add("Warnings: Do NOT infer 130/130 completed gameplay from the scan. Manual reviews and actual Play Mode results are required.");
            audit = string.Join("\n", lines.ToArray());
            Repaint();
        }
        private void AttachSelected()
        {
            GameObject selected = Selection.activeGameObject;
            if (!selected) { EditorUtility.DisplayDialog("No Spark selected", "Select the existing GameObject with SparkProExecutive and SparkEngineeringControlHub.", "OK"); return; }
            if (EditorUtility.IsPersistent(selected))
            { EditorUtility.DisplayDialog("Select scene instance", "Select the existing Spark Executive scene instance, not a prefab asset. This avoids modifying character assets unexpectedly.", "OK"); return; }
            if (selected.GetComponent("SparkProExecutive") == null || selected.GetComponent("SparkEngineeringControlHub") == null)
            { EditorUtility.DisplayDialog("Unsafe target", "The selected GameObject must already have SparkProExecutive and SparkEngineeringControlHub. No changes made.", "OK"); return; }
            string path = AssetDatabase.GetAssetPath(selected);
            if ((!string.IsNullOrEmpty(path) && path.ToLowerInvariant().Contains("level20")) ||
                selected.name.ToLowerInvariant().Contains("level20"))
            { EditorUtility.DisplayDialog("Protected", "Level 20 is protected. No changes made.", "OK"); return; }
            if (selected.GetComponent<SparkUnifiedEngineeringCoordinator>() == null)
            {
                Undo.AddComponent<SparkUnifiedEngineeringCoordinator>(selected);
                EditorUtility.SetDirty(selected);
                if (!string.IsNullOrEmpty(path)) AssetDatabase.SaveAssets();
                audit = "Added coordinator to " + selected.name + ". Review serialized fields and run Play Mode tests. Existing executor and approvals are unchanged.";
            }
            else audit = "Already attached. No duplicate created.";
        }
        private void ExportReport()
        {
            if (string.IsNullOrWhiteSpace(audit)) Audit();
            const string folder = "Reports/SuperAI_v30";
            Directory.CreateDirectory(folder);
            string filename = Path.Combine(folder, "Integration_Audit.txt");
            File.WriteAllText(filename, audit);
            Debug.Log("[Spark v30] Wrote " + Path.GetFullPath(filename));
            EditorUtility.DisplayDialog("Report saved", filename, "OK");
        }
    }
}
#endif
