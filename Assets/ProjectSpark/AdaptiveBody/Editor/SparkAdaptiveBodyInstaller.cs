#if UNITY_EDITOR
using System;
using System.Linq;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectSpark.AdaptiveBody;

namespace ProjectSpark.AdaptiveBody.Editor
{
    public static class SparkAdaptiveBodyInstaller
    {
        private const string Menu = "Project Spark/SUPER AI/Adaptive Body/";
        private const string CampaignSpark = "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";

        [MenuItem(Menu + "Setup Selected Spark (Non-destructive)")]
        public static void SetupSelected()
        {
            GameObject root = Selection.activeGameObject;
            if (root && IsProtectedLevelPrefab(AssetDatabase.GetAssetPath(root)))
            { Debug.LogError("[Adaptive Body v25] Level prefabs are protected. Select the ORIGINAL Spark character prefab instead."); return; }
            if (!root)
            { EditorUtility.DisplayDialog("Adaptive Body v25", "Select the existing Spark character root or prefab first. Nothing was modified.", "OK"); return; }
            if (PrefabUtility.IsPartOfPrefabAsset(root))
            {
                string path = AssetDatabase.GetAssetPath(root);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!Configure(contents, out bool changed) || !changed) return;
                    PrefabUtility.SaveAsPrefabAsset(contents,path);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                AssetDatabase.SaveAssets();
                Debug.Log("[Adaptive Body v25] Updated selected existing Spark prefab: " + path);
            }
            else
            {
                Undo.RegisterFullObjectHierarchyUndo(root, "Setup Spark Adaptive Body v25");
                if (!Configure(root, out bool changed) || !changed) return;
                EditorUtility.SetDirty(root);
                if (root.scene.IsValid()) EditorSceneManager.MarkSceneDirty(root.scene);
            }
        }

        private static bool IsProtectedLevelPrefab(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.IndexOf("/Level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("\\Level", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("Level_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("/Scenes/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool Configure(GameObject root, out bool changed)
        {
            changed = false;
            var owners = root.GetComponentsInChildren<SparkProCharacter>(true);
            if (owners.Length != 1)
            { Debug.LogError("[Adaptive Body v25] Setup requires one existing Spark Pro character."); return false; }
            var nativeRoot = owners[0].gameObject;
            if (root.GetComponentsInChildren<SparkTelescopicArms>(true).Length != 1 ||
                !nativeRoot.GetComponent<SparkTelescopicArms>() ||
                HasConflictingOwner<SparkAdaptiveBodyController>(root, nativeRoot) ||
                HasConflictingOwner<SparkAdaptiveBodyOrchestrator>(root, nativeRoot) ||
                HasConflictingOwner<SparkAdaptiveBodyRig>(root, nativeRoot))
            { Debug.LogError("[Adaptive Body v25] The selected hierarchy has an ambiguous native arm or body owner."); return false; }
            root = nativeRoot;
            string[] required = { "Shoulder_R", "Elbow_R", "Wrist_R", "Shoulder_L", "Elbow_L", "Wrist_L",
                "Body", "Head", "Thumb_L", "Thumb_R", "Finger0_L", "Finger0_R" };
            if (required.Any(anchor => !owners[0].ResolveOriginalAnchor(anchor)))
            { Debug.LogError("[Adaptive Body v25] The original Spark skeleton is missing a required anchor."); return false; }
            bool added = false;
            T Ensure<T>() where T : MonoBehaviour
            {
                if (root.TryGetComponent<T>(out var existing)) return existing;
                added = true;
                return root.AddComponent<T>();
            }
            var rig = Ensure<SparkAdaptiveBodyRig>();
            Ensure<SparkBodyMotionPlanner>();
            Ensure<SparkAdaptiveSpine>();
            Ensure<SparkBodyFullCycleSolver>();
            Ensure<SparkAdaptiveBodyOrchestrator>();
            Ensure<SparkAdaptiveStancePlanner>();
            Ensure<SparkAdaptiveGripDriver>();
            Ensure<SparkAdaptiveBodyVisuals>();
            Ensure<SparkAdaptiveBodyTelemetry>();
            Ensure<SparkAdaptiveBodyController>();
            bool filled = rig.BindSparkCharacter(owners[0]);
            changed = added || filled;
            if (filled) EditorUtility.SetDirty(rig);
            Debug.Log("[Adaptive Body v25] " + (rig.IsBound ? "Rig bound" :
                "Nonhumanoid rig needs binding") + " | " + rig.Describe(), root);
            return rig.IsBound;
        }

        private static bool HasConflictingOwner<T>(GameObject root, GameObject nativeRoot) where T : MonoBehaviour
        {
            var owners = root.GetComponentsInChildren<T>(true);
            return owners.Length > 1 || (owners.Length == 1 && owners[0].gameObject != nativeRoot);
        }

        [MenuItem(Menu + "Setup and Validate Campaign Spark")]
        public static void SetupCampaignSpark()
        {
            var contents = PrefabUtility.LoadPrefabContents(CampaignSpark);
            try
            {
                if (!Configure(contents, out bool changed) || !changed) return;
                PrefabUtility.SaveAsPrefabAsset(contents, CampaignSpark);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }


        [MenuItem(Menu + "AUTO SETUP: Find Existing Spark Prefabs")]
        public static void AutoSetupPrefabs()
        {
            if (!EditorUtility.DisplayDialog("Adaptive Body v25", "This will edit eligible existing Spark character prefabs. Back up your project first. Continue?", "Configure", "Cancel")) return;
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            int found=0, changed=0, skipped=0;
            for (int i=0;i<guids.Length;i++)
            {
                string path=AssetDatabase.GUIDToAssetPath(guids[i]);
                // Never edit a level prefab. Only character-prefab assets with actual SparkProCharacter.
                if (path.IndexOf("Level",StringComparison.OrdinalIgnoreCase)>=0 ||
                    path.IndexOf("/Scenes/",StringComparison.OrdinalIgnoreCase)>=0 ||
                    path.IndexOf("Spark",StringComparison.OrdinalIgnoreCase)<0)
                { skipped++; continue; }
                GameObject prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab) continue;
                MonoBehaviour[] behaviours=prefab.GetComponentsInChildren<MonoBehaviour>(true);
                bool isSpark=false;
                for (int j=0;j<behaviours.Length;j++)
                    if (behaviours[j] && behaviours[j].GetType().Name=="SparkProCharacter") { isSpark=true; break; }
                if (!isSpark) continue;
                found++;
                // Upgrade existing v24 prefabs too: Configure only adds missing v25 components.
                GameObject contents=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    MonoBehaviour[] editable=contents.GetComponentsInChildren<MonoBehaviour>(true);
                    for (int j=0;j<editable.Length;j++)
                        if (editable[j] && editable[j].GetType().Name=="SparkProCharacter")
                        {
                            if (Configure(contents, out bool modified) && modified)
                            {
                                PrefabUtility.SaveAsPrefabAsset(contents,path);
                                changed++;
                            }
                            break;
                        }
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Adaptive Body v25] Spark prefabs="+found+", newly configured="+changed+
                ", protected level prefabs skipped="+skipped+". Existing controllers unchanged.");
        }

        [MenuItem(Menu + "Validate Selected Spark")]
        public static void ValidateSelected()
        {
            GameObject root = Selection.activeGameObject;
            if (!root) { Debug.LogWarning("[Adaptive Body v25] Select the existing Spark character"); return; }
            var c = root.GetComponentInChildren<SparkAdaptiveBodyController>(true);
            if (!c) { Debug.LogWarning("[Adaptive Body v25] Setup has not run for selected character"); return; }
            string report; bool valid=c.Validate(out report);
            if (valid) Debug.Log("[Adaptive Body v25] " + report, c);
            else Debug.LogWarning("[Adaptive Body v25] " + report, c);
        }

        [MenuItem(Menu + "Open Inspector / Selected Spark")]
        public static void OpenInspector()
        {
            if (Selection.activeGameObject)
            {
                var c=Selection.activeGameObject.GetComponentInChildren<SparkAdaptiveBodyController>(true);
                if (c) { Selection.activeObject=c; EditorGUIUtility.PingObject(c); return; }
            }
            Debug.LogWarning("[Adaptive Body v25] Select and set up the original Spark character first");
        }
    }
}
#endif
