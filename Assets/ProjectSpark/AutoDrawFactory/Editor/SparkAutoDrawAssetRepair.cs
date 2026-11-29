#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory.Editor
{
    /// <summary>
    /// Repairs only the Factory's own previously generated YAML assets from v22/22.1.
    /// Explicit user opt-in; backs up the exact original bytes outside Assets.
    /// It never alters original SparkNativeWiringPlan assets or Level 20.
    /// </summary>
    internal static class SparkAutoDrawAssetRepair
    {
        private const string Root = "Assets/ProjectSpark/AutoDrawFactory/";
        private const string OldMonoScript = Root + "Runtime/SparkAutoDrawModel.cs";
        private const string RecipeScript = Root + "Runtime/SparkAutoDrawRecipe.cs";
        private const string PlanScript = Root + "Runtime/SparkAutoDrawPlan.cs";
        private static readonly Regex ScriptRef = new Regex(
            @"m_Script:\s*\{\s*fileID:\s*11500000,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*3\s*\}",
            RegexOptions.Compiled);

        [MenuItem("Project Spark/SUPER AI/Auto Draw Factory/Repair v22 Missing Scripts")]
        internal static void RepairMenu()
        {
            string oldGuid = AssetDatabase.AssetPathToGUID(OldMonoScript);
            string recipeGuid = AssetDatabase.AssetPathToGUID(RecipeScript);
            string planGuid = AssetDatabase.AssetPathToGUID(PlanScript);
            if (string.IsNullOrEmpty(oldGuid) || string.IsNullOrEmpty(recipeGuid) || string.IsNullOrEmpty(planGuid))
            {
                EditorUtility.DisplayDialog("Auto Draw Repair", "One or more Factory script files are missing. Install v22.2 and wait for compilation first.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Repair Auto Draw v22 assets?",
                "Repair YAML m_Script references only in AutoDrawFactory/AuthoringRecipes and Resources/SparkAutoDrawFactory. " +
                "Original asset bytes will be backed up outside Assets. Existing Level 20, native plans, and other files will not be changed.",
                "Back Up and Repair", "Cancel")) return;

            string projectDir = Directory.GetParent(Application.dataPath).FullName;
            string backup = Path.Combine(projectDir, "AutoDrawFactory_MigrationBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            int fixedCount = 0, alreadyCorrect = 0, skipped = 0;
            AssetDatabase.DisallowAutoRefresh();
            try
            {
                RepairDirectory(projectDir, SparkAutoDrawFactoryBuilder.Recipes, oldGuid, recipeGuid,
                    backup, ref fixedCount, ref alreadyCorrect, ref skipped);
                RepairDirectory(projectDir, SparkAutoDrawFactoryBuilder.Plans, oldGuid, planGuid,
                    backup, ref fixedCount, ref alreadyCorrect, ref skipped);
            }
            finally
            {
                AssetDatabase.AllowAutoRefresh();
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            }
            Debug.Log("[Auto Draw Factory v22.2] Missing-script migration: repaired=" + fixedCount +
                      ", already correct=" + alreadyCorrect + ", skipped=" + skipped +
                      ". Backup=" + (fixedCount > 0 ? backup : "not required"));
            EditorUtility.DisplayDialog("Auto Draw Repair Finished",
                "Repaired: " + fixedCount + "\nAlready correct: " + alreadyCorrect +
                "\nSkipped: " + skipped + "\nBackup: " + (fixedCount > 0 ? backup : "not required") +
                "\n\nNow run IMPORT NATIVE PLANS, then SCAN.", "OK");
        }

        private static void RepairDirectory(string projectDir, string assetsDir,
            string oldGuid, string newGuid, string backupRoot,
            ref int fixedCount, ref int alreadyCorrect, ref int skipped)
        {
            string absoluteDir = Path.Combine(projectDir, assetsDir.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(absoluteDir)) return;
            foreach (string file in Directory.GetFiles(absoluteDir, "*.asset", SearchOption.TopDirectoryOnly))
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                if (stem.Equals("Level_020_Recipe", StringComparison.OrdinalIgnoreCase) ||
                    stem.Equals("Level_020_AutoDraw", StringComparison.OrdinalIgnoreCase))
                { skipped++; continue; }

                string source = File.ReadAllText(file);
                if (!source.StartsWith("%YAML", StringComparison.Ordinal))
                { skipped++; Debug.LogWarning("[Auto Draw Factory] Non-text asset not changed: " + file); continue; }
                Match match = ScriptRef.Match(source);
                if (!match.Success)
                { skipped++; Debug.LogWarning("[Auto Draw Factory] Unexpected m_Script in " + file); continue; }
                string found = match.Groups[1].Value;
                if (string.Equals(found, newGuid, StringComparison.OrdinalIgnoreCase))
                { alreadyCorrect++; continue; }
                if (!string.Equals(found, oldGuid, StringComparison.OrdinalIgnoreCase))
                { skipped++; Debug.LogWarning("[Auto Draw Factory] Unknown script GUID; left untouched: " + file); continue; }

                string relative = file.Substring(projectDir.Length).TrimStart(Path.DirectorySeparatorChar);
                string backupPath = Path.Combine(backupRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                File.Copy(file, backupPath, false);
                string updated = source.Substring(0, match.Groups[1].Index) + newGuid +
                                 source.Substring(match.Groups[1].Index + match.Groups[1].Length);
                File.WriteAllText(file, updated);
                fixedCount++;
            }
        }
    }
}
#endif
