using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Gameplay.Shelf.Editor
{
    // Editor-only, read-only diagnostic. Does not invoke native repair or movement.
    public static class SparkDigitalShelfV61ContextAudit
    {
        private static T One<T>(Scene scene) where T : Component
        {
            T result = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var candidate in root.GetComponentsInChildren<T>(true))
                {
                    if (result) throw new InvalidOperationException("Multiple " + typeof(T).Name);
                    result = candidate;
                }
            if (!result) throw new InvalidOperationException("Missing " + typeof(T).Name);
            return result;
        }

        private static string Describe(UnityEngine.Object obj)
        {
            return obj ? obj.name + " #" + obj.GetInstanceID() : "none";
        }

        private static string Field(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) return "field unavailable";
            var value = field.GetValue(target);
            if (value is UnityEngine.Object obj) return Describe(obj);
            return value == null ? "null" : value.ToString();
        }

        [MenuItem("Tools/Project Spark/Digital Shelf V6/03 Capture lifecycle context (Read Only)")]
        private static void Capture()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.name != "MainMenu")
                throw new InvalidOperationException("MainMenu must be active.");
            var controller = One<SparkLevelShelfController>(scene);
            var shelf = One<SparkObjectShelf>(scene);
            var manual = One<SparkManualShelfPlacement>(scene);
            var presentation = One<SparkDigitalShelfV4Presentation>(scene);
            var so = new SerializedObject(controller);
            var manager = so.FindProperty("levelManager").objectReferenceValue as LevelGamePlayManager;
            var active = manager ? manager.ActiveLevel : null;
            var configs = so.FindProperty("configurations");
            var report = new StringBuilder(8192);
            report.AppendLine("Editor-only snapshot. No scene, inventory or save modifications.");
            report.AppendLine("UTC=" + DateTime.UtcNow.ToString("O") + " frame=" + Time.frameCount);
            report.AppendLine("Active level=" + Describe(active));
            report.AppendLine("Manager=" + Describe(manager) + " enabled=" + (manager && manager.isActiveAndEnabled));
            report.AppendLine("Controller enabled=" + controller.isActiveAndEnabled + " InventoryReady=" + controller.InventoryReady + " generation=" + Field(controller,"generation") + " configuredLevel=" + Field(controller,"configuredLevel") + " applying=" + Field(controller,"applying"));
            report.AppendLine("Controller shelf=" + Describe(so.FindProperty("objectShelf").objectReferenceValue) + " actual shelf=" + Describe(shelf));
            report.AppendLine("Controller manual=" + Describe(so.FindProperty("manualPlacement").objectReferenceValue) + " actual manual=" + Describe(manual));
            report.AppendLine("Shelf enabled=" + shelf.isActiveAndEnabled + " initialized=" + Field(shelf,"initialized") + " presentation=" + presentation.LastStatus);
            report.AppendLine("Manual enabled=" + manual.isActiveAndEnabled + " selection=" + manual.HasSelection);
            int matches = 0;
            if (configs != null && configs.isArray)
                for (int i = 0; i < configs.arraySize; i++)
                {
                    var entry = configs.GetArrayElementAtIndex(i);
                    var definition = entry.FindPropertyRelative("level").objectReferenceValue;
                    if (!active || definition != active) continue;
                    matches++;
                    report.AppendLine("MATCH configuration " + i + " items=" + entry.FindPropertyRelative("availableItems").arraySize);
                }
            report.AppendLine("Exact active-level matches=" + matches);
            if (!active) report.AppendLine("LEAD: No active level at capture.");
            else if (matches == 0) report.AppendLine("LEAD: No exact authored configuration for active level.");
            else if (!controller.isActiveAndEnabled) report.AppendLine("LEAD: Level shelf controller disabled/inactive.");
            else if (!controller.InventoryReady) report.AppendLine("LEAD: Configured level has not reached inventory-ready state; inspect [LevelShelf] logs.");
            var items = shelf.RegisteredItems;
            var slots = shelf.RegisteredSlots;
            if (items != null) foreach (var item in items)
            {
                if (!item) continue;
                var preferred = item.PreferredStorageSlot;
                var parent = item.GetComponentInParent<SparkShelfSlot>(true);
                var target = preferred ? preferred : parent;
                bool registered = false;
                if (slots != null) foreach (var slot in slots) if (slot && slot == target) registered = true;
                report.AppendLine("ITEM " + item.ItemId + " #" + item.GetInstanceID() + " active=" + item.isActiveAndEnabled + " touch=" + item.AllowTouch + " moving=" + item.IsMoving + " current=" + Describe(item.CurrentSlot) + " preferred=" + Describe(preferred) + " parentSlot=" + Describe(parent) + " targetRegistered=" + registered + " targetActive=" + (target && target.isActiveAndEnabled) + " targetAccepts=" + (target && target.CanAccept(item)) + " targetOccupant=" + (target ? Describe(target.Occupant) : "none"));
            }
            var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports/SparkDigitalShelfV6"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "LifecycleContext_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".txt");
            File.WriteAllText(path, report.ToString(), new UTF8Encoding(false));
            Debug.Log("[DigitalShelfV6.1] Read-only context report: " + path);
        }
    }
}
