#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    /// <summary>
    /// Explicit evidence ingestion: each CSV record is an authored engineering instruction.
    /// Never infers a connection from physical proximity or a terminal-name guess.
    /// Headers: id,action,fromId,toId,targetId,evidence,dependsOn
    /// </summary>
    internal static class SparkAutoDrawRecipeCsvImport
    {
        internal static bool TryAutoLoad(SparkAutoDrawFactoryBuilder.LevelCandidate candidate, SparkAutoDrawRecipe recipe)
        {
            // Opt-in source convention: an authored engineering CSV, never inferred geometry.
            // Example: Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV/Level_003_AutoDraw.csv
            string csv = "Assets/ProjectSpark/AutoDrawFactory/AuthoringCSV/Level_" +
                candidate.level.ToString("000") + "_AutoDraw.csv";
            TextAsset source = AssetDatabase.LoadAssetAtPath<TextAsset>(csv);
            if (!source) return false;
            string evidenceTag = "AUTO_CSV|" + csv + "|" + AssetDatabase.GetAssetDependencyHash(csv);
            if (recipe.authoringEvidence == evidenceTag) return false;
            if (recipe.steps != null && recipe.steps.Count > 0 &&
                !string.IsNullOrEmpty(recipe.authoringEvidence) &&
                !recipe.authoringEvidence.StartsWith("AUTO_CSV|", StringComparison.Ordinal))
                return false; // respect manually authored recipe edits
            List<List<string>> rows;
            try { rows = ReadCsv(source.text); }
            catch (Exception e) { Debug.LogError("[Auto Draw Factory] " + csv + ": " + e.Message); return false; }
            if (rows.Count < 2) return false;
            var map = new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            for (int i=0; i<rows[0].Count; i++) map[rows[0][i].Trim()] = i;
            if (!map.ContainsKey("id") || !map.ContainsKey("action") || !map.ContainsKey("evidence"))
            { Debug.LogError("[Auto Draw Factory] Missing id/action/evidence columns in " + csv); return false; }
            var steps = new List<SparkAutoDrawStep>();
            for (int i=1; i<rows.Count; i++)
            {
                var row = rows[i];
                string id = Get(row, map, "id");
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (!Enum.TryParse(Get(row, map, "action"), true, out SparkAutoDrawActionKind kind))
                { Debug.LogError("[Auto Draw Factory] Unknown action at " + csv + ":" + (i+1)); return false; }
                steps.Add(new SparkAutoDrawStep
                {
                    id=id, action=kind, fromId=Get(row,map,"fromId"), toId=Get(row,map,"toId"),
                    targetId=Get(row,map,"targetId"), evidence=Get(row,map,"evidence"),
                    dependsOn=Get(row,map,"dependsOn")
                });
            }
            if (steps.Count == 0) return false;
            Undo.RecordObject(recipe, "Sync authored Auto Draw CSV source");
            recipe.steps = steps;
            recipe.authoringEvidence = evidenceTag;
            if (!recipe.layoutPrefab) recipe.layoutPrefab = candidate.prefab;
            if (string.IsNullOrWhiteSpace(recipe.layoutName) && candidate.prefab) recipe.layoutName = candidate.prefab.name;
            EditorUtility.SetDirty(recipe);
            return true;
        }
        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Import Authored Recipe CSV")]
        private static void Import()
        {
            string path = EditorUtility.OpenFilePanel("Select authoritative Auto Draw recipe CSV", Application.dataPath, "csv");
            if (string.IsNullOrEmpty(path)) return;
            string filename = Path.GetFileNameWithoutExtension(path);
            var m = System.Text.RegularExpressions.Regex.Match(filename, @"(?:Level[_ -]?0*)(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out int level) || level < 1)
            {
                EditorUtility.DisplayDialog("Missing level ID", "Name the file Level_023_Recipe.csv, for example. No data was imported.", "OK");
                return;
            }
            if (level == 20) { EditorUtility.DisplayDialog("Protected level", "Level 20 must remain unchanged. Use the existing authored review workflow.", "OK"); return; }
            var candidate = SparkAutoDrawFactoryBuilder.Discover().Find(x => x.level == level);
            if (candidate == null) { EditorUtility.DisplayDialog("Unknown level", "Level " + level + " was not discovered in the Unity project. Register its authored level/layout first.", "OK"); return; }
            var rows = ReadCsv(File.ReadAllText(path));
            if (rows.Count < 2) { EditorUtility.DisplayDialog("Empty recipe", "No action records found.", "OK"); return; }
            var headers = rows[0];
            var indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Count; i++) indices[headers[i].Trim()] = i;
            if (!indices.ContainsKey("id") || !indices.ContainsKey("action") || !indices.ContainsKey("evidence"))
            {
                EditorUtility.DisplayDialog("CSV schema", "Required columns: id,action,evidence. Optional: fromId,toId,targetId,dependsOn.", "OK"); return;
            }
            var steps = new List<SparkAutoDrawStep>();
            for (int i = 1; i < rows.Count; i++)
            {
                var row = rows[i];
                string action = Get(row, indices, "action");
                if (string.IsNullOrWhiteSpace(action) && string.IsNullOrWhiteSpace(Get(row, indices, "id"))) continue;
                if (!Enum.TryParse(action, true, out SparkAutoDrawActionKind kind))
                { EditorUtility.DisplayDialog("Unknown action", "Row " + (i+1) + " has unsupported action: " + action, "OK"); return; }
                steps.Add(new SparkAutoDrawStep
                {
                    id = Get(row, indices, "id"), action = kind,
                    fromId = Get(row, indices, "fromId"), toId = Get(row, indices, "toId"),
                    targetId = Get(row, indices, "targetId"),
                    evidence = Get(row, indices, "evidence"), dependsOn = Get(row, indices, "dependsOn")
                });
            }
            string source = "Author-provided CSV: " + path + "; imported " + DateTime.UtcNow.ToString("u");
            if (!EditorUtility.DisplayDialog("Import authored engineering actions?", "Level " + level + ": " + steps.Count + " action records will REPLACE this level's authoring recipe contents (not existing approved plans). Source: " + path + "\n\nContinue?", "Import Draft", "Cancel")) return;
            var recipe = SparkAutoDrawFactoryBuilder.EnsureRecipe(candidate);
            Undo.RecordObject(recipe, "Import explicit authored Auto Draw recipe");
            recipe.steps = steps;
            recipe.authoringEvidence = source;
            if (!recipe.layoutPrefab) recipe.layoutPrefab = candidate.prefab;
            if (string.IsNullOrEmpty(recipe.layoutName) && candidate.prefab) recipe.layoutName = candidate.prefab.name;
            EditorUtility.SetDirty(recipe);
            AssetDatabase.SaveAssets();
            string result = SparkAutoDrawFactoryBuilder.Generate(candidate);
            AssetDatabase.SaveAssets();
            Selection.activeObject = recipe;
            Debug.Log("[Auto Draw Factory] Imported " + steps.Count + " authored actions. " + result);
        }
        private static string Get(List<string> row, Dictionary<string, int> map, string key)
        {
            if (map.TryGetValue(key, out int i) && i >= 0 && i < row.Count) return row[i].Trim();
            return "";
        }
        private static List<List<string>> ReadCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new System.Text.StringBuilder();
            bool quoted = false;
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            for (int i=0; i<text.Length; i++)
            {
                char c = text[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = !quoted;
                }
                else if (!quoted && (c == ',' || c == '\n'))
                {
                    row.Add(cell.ToString()); cell.Length = 0;
                    if (c == '\n') { if (row.Count > 1 || row[0].Length > 0) rows.Add(row); row = new List<string>(); }
                }
                else cell.Append(c);
            }
            if (quoted) throw new FormatException("Unclosed quote in authored CSV");
            if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
#endif
