using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.ManualCompletion.Editor
{
    internal static class SparkDacReferenceBindingAudit
    {
        private const string Menu = "Project Spark/Grand OMEGA Manual/DAC reference audit/";
        private const string ReportFolder = "Reports/Grand_Omega_V30_Manual";

        [MenuItem(Menu + "01 - Audit authored Levels 41 and 42 (read only)")]
        private static void AuditAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Run the authored audit in Edit Mode.");
                return;
            }
            var report = new StringBuilder();
            report.AppendLine("DAC_REFERENCE authored asset audit (read only)");
            var definitions = new List<SparkLevelDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:SparkLevelDefinition"))
            {
                var def = AssetDatabase.LoadAssetAtPath<SparkLevelDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (def && (def.LevelNumber == 41 || def.LevelNumber == 42))
                    definitions.Add(def);
            }
            report.AppendLine("Matching definitions: " + definitions.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:SparkLevelLayoutCatalog"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var catalog = AssetDatabase.LoadAssetAtPath<SparkLevelLayoutCatalog>(path);
                if (!catalog) continue;
                foreach (var def in definitions)
                {
                    var layout = catalog.GetPrefab(def);
                    if (!layout) continue;
                    string assetPath = AssetDatabase.GetAssetPath(layout);
                    report.AppendLine("Catalog: " + path + " | level=" + def.LevelNumber +
                        " | prefab=" + assetPath + " | definition=" + AssetDatabase.GetAssetPath(def));
                    string key = def.LevelNumber + ":" + assetPath + ":" + PathOf(layout.transform);
                    if (seen.Add(key))
                        DescribeLayout(layout, report, null);
                }
            }
            if (seen.Count == 0)
                report.AppendLine("No catalogue match. Select the authored layout prefab and use menu 02.");
            Save(report, "AUTHORED");
        }

        [MenuItem(Menu + "02 - Audit selected layout or source (read only)")]
        private static void AuditSelected()
        {
            var selected = Selection.activeGameObject;
            if (!selected)
            {
                Debug.LogWarning("Select Level 41/42 layout or DAC_REFERENCE first.");
                return;
            }
            var report = new StringBuilder();
            report.AppendLine("Selected DAC_REFERENCE audit | playMode=" + Application.isPlaying);
            var layout = selected.GetComponentInParent<SparkLevelLayout>(true);
            if (!layout) layout = selected.GetComponentInChildren<SparkLevelLayout>(true);
            SparkElectricalNetworkGraph graph = null;
            if (Application.isPlaying)
            {
                int count = 0;
                foreach (var solver in UnityEngine.Object.FindObjectsByType<SparkElectricalSolver>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!solver.isActiveAndEnabled || solver.CurrentGraph == null) continue;
                    graph = solver.CurrentGraph;
                    count++;
                }
                if (count != 1)
                {
                    report.AppendLine("Graph omitted: active solver graph count=" + count);
                    graph = null;
                }
            }
            if (layout) DescribeLayout(layout, report, graph);
            else
            {
                var supply = selected.GetComponentInParent<SparkPowerSupply>(true);
                if (supply && IsTarget(supply)) DescribeSource(supply, report, graph);
                else report.AppendLine("No matching layout or DAC_REFERENCE source.");
            }
            Save(report, "SELECTED");
        }

        private static bool IsTarget(SparkPowerSupply source)
        {
            return source && string.Equals(source.name, "DAC_REFERENCE", StringComparison.OrdinalIgnoreCase);
        }

        private static void DescribeLayout(SparkLevelLayout layout, StringBuilder report,
            SparkElectricalNetworkGraph graph)
        {
            var def = layout.LevelDefinition;
            report.AppendLine("Layout: " + PathOf(layout.transform) +
                " | level=" + (def ? def.LevelNumber.ToString() : "unknown"));
            int matches = 0;
            var relevant = new HashSet<SparkTerminal>();
            foreach (var supply in layout.GetComponentsInChildren<SparkPowerSupply>(true))
            {
                if (!IsTarget(supply)) continue;
                matches++;
                DescribeSource(supply, report, graph);
                if (supply.PositiveTerminal) relevant.Add(supply.PositiveTerminal);
                if (supply.NegativeTerminal) relevant.Add(supply.NegativeTerminal);
                foreach (var terminal in supply.GetComponentsInChildren<SparkTerminal>(true))
                    if (terminal) relevant.Add(terminal);
            }
            report.AppendLine("DAC_REFERENCE matches: " + matches);
            foreach (var bindings in layout.GetComponentsInChildren<SparkLevelSceneBindings>(true))
            {
                var serialized = new SerializedObject(bindings);
                var entries = serialized.FindProperty("terminals");
                if (entries == null || !entries.isArray) continue;
                report.AppendLine("Binding table: " + PathOf(bindings.transform));
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var idProp = entry.FindPropertyRelative("id");
                    var terminalProp = entry.FindPropertyRelative("terminal");
                    if (idProp == null || terminalProp == null) continue;
                    string id = idProp.stringValue ?? "";
                    var terminal = terminalProp.objectReferenceValue as SparkTerminal;
                    if ((terminal && relevant.Contains(terminal)) ||
                        id.IndexOf("DAC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        id.IndexOf("REF", StringComparison.OrdinalIgnoreCase) >= 0)
                        report.AppendLine("  " + id + " => " + TerminalInfo(terminal, graph));
                }
            }
        }

        private static void DescribeSource(SparkPowerSupply source, StringBuilder report,
            SparkElectricalNetworkGraph graph)
        {
            report.AppendLine("Source: " + PathOf(source.transform) +
                " | state=" + source.State + " | electricalEnabled=" + source.ElectricalEnabled +
                " | voltage=" + source.OutputVoltage);
            report.AppendLine("  PositiveTerminal: " + TerminalInfo(source.PositiveTerminal, graph));
            report.AppendLine("  NegativeTerminal: " + TerminalInfo(source.NegativeTerminal, graph));
            if (source.PositiveTerminal && source.PositiveTerminal == source.NegativeTerminal)
                report.AppendLine("  WARNING: both references point to the same terminal.");
            var children = source.GetComponentsInChildren<SparkTerminal>(true);
            report.AppendLine("  Child terminals: " + children.Length);
            foreach (var t in children)
            {
                if (!t) continue;
                report.AppendLine("    " + TerminalInfo(t, graph) +
                    " | ownerMatches=" + (t.Owner == source));
            }
            if (children.Length < 2)
                report.AppendLine("  REVIEW: fewer than two child terminals. Do not invent a return terminal.");
            report.AppendLine("  Source prefab path: " + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(source.gameObject));
        }

        private static string TerminalInfo(SparkTerminal t, SparkElectricalNetworkGraph graph)
        {
            if (!t) return "NULL / missing";
            string node = graph == null ? "not inspected" :
                (graph.TryGetNode(t, out int n) ? n.ToString() : "unmapped");
            return PathOf(t.transform) +
                " | owner=" + (t.Owner ? PathOf(t.Owner.transform) : "NULL") +
                " | kind=" + t.Kind + " | polarity=" + t.Polarity +
                " | activeSelf=" + t.gameObject.activeSelf +
                " | enabled=" + t.enabled + " | node=" + node;
        }

        private static string PathOf(Transform t)
        {
            if (!t) return "(none)";
            string path = t.name;
            while (t.parent)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static void Save(StringBuilder report, string kind)
        {
            Directory.CreateDirectory(ReportFolder);
            string path = Path.Combine(ReportFolder,
                "DAC_REFERENCE_" + kind + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff") + ".txt");
            File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
            Debug.Log(report.ToString() + "\nReport: " + Path.GetFullPath(path));
        }
    }
}
