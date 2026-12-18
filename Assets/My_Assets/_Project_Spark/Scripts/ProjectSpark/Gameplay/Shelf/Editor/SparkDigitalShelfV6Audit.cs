using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    // Read-only certification aid. Never changes the scene or runs a level.
    public static class SparkDigitalShelfV6Audit
    {
        private static T One<T>(Scene scene) where T : Component
        {
            T result = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var candidate in root.GetComponentsInChildren<T>(true))
                {
                    if (result) throw new InvalidOperationException("Multiple " + typeof(T).Name + " instances; audit requires one.");
                    result = candidate;
                }
            if (!result) throw new InvalidOperationException("Missing " + typeof(T).Name);
            return result;
        }
        private static Scene RequireScene(bool live)
        {
            if (EditorApplication.isPlaying != live) throw new InvalidOperationException(live ? "Enter Play Mode first." : "Stop Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.name != "MainMenu" || (!live && scene.isDirty))
                throw new InvalidOperationException("Open MainMenu; save intentional edits before the static audit.");
            return scene;
        }
        private static string Save(string file, StringBuilder report)
        {
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports/SparkDigitalShelfV6"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, file);
            File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
            Debug.Log("[DigitalShelfV6] Report: " + path);
            return path;
        }
        [MenuItem("Tools/Project Spark/Digital Shelf V6/01 Audit authored configurations (Read Only)")]
        private static void Audit()
        {
            var scene = RequireScene(false);
            var controller = One<SparkLevelShelfController>(scene);
            var shelf = One<SparkObjectShelf>(scene);
            var presentation = One<SparkDigitalShelfV4Presentation>(scene);
            var report = new StringBuilder(16384);
            var configs = new SerializedObject(controller).FindProperty("configurations");
            if (configs == null || !configs.isArray) throw new InvalidOperationException("Native configurations field unavailable.");
            var stock = new HashSet<SparkShelfItem>();
            var levels = new HashSet<UnityEngine.Object>();
            int refs = 0, nullRefs = 0, nullLevels = 0, duplicates = 0, missingSlots = 0, conflicts = 0, foreign = 0;
            report.AppendLine("Static audit only. Does not certify runtime placement, all campaign levels, or virtual storage.");
            report.AppendLine("Scene: " + scene.path);
            for (int i = 0; i < configs.arraySize; i++)
            {
                var entry = configs.GetArrayElementAtIndex(i);
                var level = entry.FindPropertyRelative("level").objectReferenceValue;
                var items = entry.FindPropertyRelative("availableItems");
                if (!level) nullLevels++; else if (!levels.Add(level)) duplicates++;
                report.AppendLine("\nCONFIG " + i + " | " + (level ? level.name : "NULL LEVEL") + " | " + (level ? AssetDatabase.GetAssetPath(level) : "") + " | refs=" + items.arraySize);
                var used = new HashSet<SparkShelfSlot>();
                var seen = new HashSet<SparkShelfItem>();
                for (int j = 0; j < items.arraySize; j++)
                {
                    refs++;
                    var item = items.GetArrayElementAtIndex(j).objectReferenceValue as SparkShelfItem;
                    if (!item) { nullRefs++; report.AppendLine("  NULL ITEM"); continue; }
                    stock.Add(item);
                    bool repeated = !seen.Add(item);
                    bool underRack = item.transform.IsChildOf(presentation.transform);
                    if (!underRack) foreign++;
                    var slot = item.PreferredStorageSlot ? item.PreferredStorageSlot : item.GetComponentInParent<SparkShelfSlot>(true);
                    bool valid = slot && slot.Kind == SparkShelfSlotKind.Storage && slot.transform.IsChildOf(presentation.transform);
                    if (!valid) missingSlots++;
                    bool conflict = valid && !repeated && !used.Add(slot);
                    if (conflict) conflicts++;
                    report.AppendLine("  " + item.ItemId + " | " + item.StorageLabel + " | " + (valid ? slot.SlotId : "NO AUTHORED STORAGE") + (repeated ? " | DUPLICATE ITEM" : "") + (conflict ? " | SLOT CONFLICT" : "") + (!underRack ? " | OUTSIDE RACK" : ""));
                }
            }
            report.AppendLine("\nSUMMARY: configs=" + configs.arraySize + " distinct level assets=" + levels.Count + " item refs=" + refs + " distinct items=" + stock.Count);
            report.AppendLine("Null levels=" + nullLevels + " repeated level entries=" + duplicates + " null item refs=" + nullRefs + " missing authored slot leads=" + missingSlots + " slot conflict leads=" + conflicts + " outside rack refs=" + foreign);
            report.AppendLine("Native shelf: " + shelf.name + "; presentation: " + presentation.name);
            Save("AuthoredConfigurations.txt", report);
        }
        [MenuItem("Tools/Project Spark/Digital Shelf V6/02 Capture native stock state (Play Mode)")]
        private static void Live()
        {
            var scene = RequireScene(true);
            var shelf = One<SparkObjectShelf>(scene);
            var controller = One<SparkLevelShelfController>(scene);
            var presentation = One<SparkDigitalShelfV4Presentation>(scene);
            var report = new StringBuilder(8192);
            int storage = 0, bench = 0, unbound = 0, moving = 0, mismatch = 0;
            report.AppendLine("Runtime snapshot only; no component moves or state changes.");
            report.AppendLine("InventoryReady=" + controller.InventoryReady + " Presentation=" + presentation.LastStatus);
            var items = shelf.RegisteredItems;
            if (items != null) foreach (var item in items)
            {
                if (!item) continue;
                var slot = item.CurrentSlot;
                bool consistent = slot && slot.InstalledItem == item;
                if (item.IsMoving) moving++; else if (!slot) unbound++; else if (!consistent) mismatch++;
                else if (item.IsInStorage) storage++; else if (item.IsAtWorkbench) bench++;
                report.AppendLine(item.ItemId + " | " + item.StorageLabel + " | active=" + item.isActiveAndEnabled + " | touch=" + item.AllowTouch + " | moving=" + item.IsMoving + " | slot=" + (slot ? slot.SlotId : "none") + " | installed=" + consistent);
            }
            report.AppendLine("SUMMARY: stored=" + storage + " workbench=" + bench + " unbound=" + unbound + " moving=" + moving + " occupancy mismatch=" + mismatch);
            var slots = shelf.RegisteredSlots;
            if (slots != null) foreach (var slot in slots) if (slot)
                report.AppendLine("SLOT " + slot.SlotId + " | " + slot.Kind + " | active=" + slot.isActiveAndEnabled + " | occupant=" + (slot.Occupant ? slot.Occupant.ItemId : "none"));
            Save("LiveNativeStock_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".txt", report);
        }
    }
}
