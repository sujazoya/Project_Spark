#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using ProjectSpark.FlyingRoboReplacement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FlyingRoboReplacement.Editor
{
    /// <summary>
    /// Staged conversion of the ACTUAL SparkV5Pro prefab. No scene, native tool,
    /// approval, Level 20, electrical asset or original prefab is modified.
    /// </summary>
    public static class SparkFlyingRoboAutoMigration
    {
        private const string Root = "Assets/ProjectSpark/FlyingRoboReplacement";
        private const string Model = Root + "/Generated/Spark_FlyingRobo_Visual.prefab";
        private const string Output = Root + "/Generated/SparkV5Pro_FlyingRobo_AUTO_STAGED.prefab";
        private const string Menu = "Project Spark/SUPER AI/Flying Robo v4/";

        [MenuItem(Menu + "1 - AUTO BUILD AND STAGE EXISTING SPARK V5")]
        public static void BuildAndStage()
        {
            ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogError("[Flying Robo v4] Exit Play Mode first."); return; }
            var current = LocateSource();
            if (!current)
            { Debug.LogError("[Flying Robo v4] Can't identify the ORIGINAL Spark V5 prefab. Select its prefab in Project and retry."); return; }
            string sourcePath = AssetDatabase.GetAssetPath(current);
            if (string.IsNullOrEmpty(sourcePath) || !sourcePath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            { Debug.LogError("[Flying Robo v4] Source must be a real saved prefab, not a scene instance."); return; }
            if (sourcePath == Output || sourcePath.Contains("FlyingRoboReplacement"))
            { Debug.LogError("[Flying Robo v4] Select the original SparkV5Pro prefab, not a staged replacement."); return; }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Model))
                SparkRobotPrefabAssembler.BuildModel();
            var visualModel = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if (!visualModel)
            { Debug.LogError("[Flying Robo v4] Missing imported GLB geometry. Complete the OBJ import first."); return; }
            if (!AssetDatabase.IsValidFolder(Root + "/Generated"))
                AssetDatabase.CreateFolder(Root,"Generated");
            var stagedPrevious = AssetDatabase.LoadAssetAtPath<GameObject>(Output);
            if (stagedPrevious && !EditorUtility.DisplayDialog("Replace staged copy?",
                    "A staged replacement already exists. Back it up and recreate it from the ORIGINAL Spark V5? No original gameplay prefab will change.",
                    "Back up and restage", "Cancel")) return;
            if (stagedPrevious)
            {
                string path = AssetDatabase.GetAssetPath(stagedPrevious);
                string backup = Root + "/Generated/Backup_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".prefab";
                if (!AssetDatabase.CopyAsset(path, backup))
                { Debug.LogError("[Flying Robo v4] Unable to back up existing staged prefab."); return; }
            }
            GameObject root = null;
            try
            {
                root = PrefabUtility.LoadPrefabContents(sourcePath);
                root.name = "SparkV5Pro_FlyingRobo_AUTO_STAGED";
                // Existing flight controller is authoritative; don't add the v3 motor or another navigation agent.
                var flight = root.GetComponent<SparkV5FlightController>();
                var executive = root.GetComponent<SparkProExecutive>();
                var director = root.GetComponent<SparkNativeWireDirector>();
                var cinematic = root.GetComponent<SparkNativeWireCinematic>();
                var character = root.GetComponent<SparkProCharacter>();
                var arms = root.GetComponent<SparkTelescopicArms>();
                var bridge = root.GetComponent<SparkTelescopicNativeWireBridge>();
                if (!flight || !executive || !director || !cinematic || !character || !arms || !bridge)
                { Debug.LogError("[Flying Robo v4] Original Spark prefab lacks one or more required EXISTING components. No staged asset created. flight="+!!flight+" executive="+!!executive+" director="+!!director+" cinematic="+!!cinematic+" character="+!!character+" arms="+!!arms+" handBridge="+!!bridge); return; }
                if (root.GetComponentInChildren<SparkRobotVisualRig>(true))
                { Debug.LogError("[Flying Robo v4] Original source already contains a Flying Robo visual. Refusing duplicate."); return; }
                // Match hand IDs present in this particular SparkV5Pro prefab. Never match a new visual wrist.
                var nativeL = FindOriginalAnchor(character, root.transform, "Wrist_L");
                var nativeR = FindOriginalAnchor(character, root.transform, "Wrist_R");
                if (!nativeL || !nativeR || nativeL == nativeR)
                { Debug.LogError("[Flying Robo v4] Missing distinct original Wrist_L and Wrist_R anchors. No staged asset created."); return; }
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(visualModel);
                if (!instance) instance = UnityEngine.Object.Instantiate(visualModel);
                instance.name = "FlyingRobo_Visual_Only";
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                var rig = instance.GetComponent<SparkRobotVisualRig>();
                if (!rig) { Debug.LogError("[Flying Robo v4] Visual mesh prefab has no SparkRobotVisualRig."); return; }
                var visualBridge = root.GetComponent<SparkRobotReplacementBridge>();
                if (!visualBridge) visualBridge = root.AddComponent<SparkRobotReplacementBridge>();
                visualBridge.Configure(rig, nativeL, nativeR);
                var readiness = root.GetComponent<SparkFlyingRoboReadiness>();
                if (!readiness) readiness = root.AddComponent<SparkFlyingRoboReadiness>();
                readiness.Configure(flight, director, cinematic, character, bridge, rig, nativeL, nativeR);
                // Deliberately retain legacy renderers until verified. No collider, NavMeshAgent,
                // player tool or engine component is disabled or replaced.
                var asset = PrefabUtility.SaveAsPrefabAsset(root, Output);
                if (!asset) throw new InvalidOperationException("PrefabUtility.SaveAsPrefabAsset returned null");
                AssetDatabase.SaveAssets();
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
                Debug.Log("[Flying Robo v4] STAGED: " + Output + " | native wrists auto-bound | original retained: " + sourcePath + ". Flight engine reused: SparkV5FlightController. Run audit; test before making default.");
            }
            finally { if (root) PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem(Menu + "2 - AUDIT STAGED FLIGHT / ORIGINAL HANDS")]
        public static void Audit()
        {
            var selected = Selection.activeGameObject;
            if (!selected) selected = AssetDatabase.LoadAssetAtPath<GameObject>(Output);
            if (!selected) { Debug.LogWarning("[Flying Robo v4] No staged prefab found."); return; }
            var flight = selected.GetComponent<SparkV5FlightController>();
            var director = selected.GetComponent<SparkNativeWireDirector>();
            var cinematic = selected.GetComponent<SparkNativeWireCinematic>();
            var executive = selected.GetComponent<SparkProExecutive>();
            var character = selected.GetComponent<SparkProCharacter>();
            var arms = selected.GetComponent<SparkTelescopicArms>();
            var nativeBridge = selected.GetComponent<SparkTelescopicNativeWireBridge>();
            var rig = selected.GetComponentInChildren<SparkRobotVisualRig>(true);
            var visualBridge = selected.GetComponent<SparkRobotReplacementBridge>();
            var readiness = selected.GetComponent<SparkFlyingRoboReadiness>();
            var l = FindExact(selected.transform, "Wrist_L");
            var r = FindExact(selected.transform, "Wrist_R");
            int extraMotors = 0;
            foreach (var m in selected.GetComponents<MonoBehaviour>())
                if (m && (m.GetType().Name == "SparkFlyingBodyMotor" || m.GetType().Name == "SparkFlyingBodyGateway")) extraMotors++;
            bool ok = flight && director && cinematic && executive && character && arms && nativeBridge &&
                      rig && visualBridge && visualBridge.ReadyForVisualReplacement && readiness && l && r && l != r && extraMotors == 0;
            string message = "[Flying Robo v4] " + (ok ? "STAGED COMPONENT AUDIT PASS" : "STAGED COMPONENT AUDIT FAILED") +
                 "\nFlight="+!!flight+" NativeDirector="+!!director+" Cinematic="+!!cinematic+
                 " Executive="+!!executive+" Character="+!!character+" TelescopicArms="+!!arms+
                 " NativeBridge="+!!nativeBridge+" VisualRig="+!!rig+" VisualHandBindings="+
                 (visualBridge && visualBridge.ReadyForVisualReplacement)+" ExtraFlightMotors="+extraMotors+
                 "\nThis is a structural audit only. The GLB is unskinned; hands visually FOLLOW the native wrists. " +
                 "Native wire/flight safety and Level 96/98 gameplay still require actual Unity Play Mode tests.";
            if (ok) Debug.Log(message,selected); else Debug.LogError(message,selected);
        }

        private static GameObject LocateSource()
        {
            var go = Selection.activeGameObject;
            if (go)
            {
                var p = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (p && p.GetComponent<SparkProExecutive>()) return p;
                if (AssetDatabase.Contains(go) && go.GetComponent<SparkProExecutive>()) return go;
            }
            const string expected = "Assets/ProjectSpark/SparkV5/Pro/Generated/SparkV5Pro.prefab";
            var found = AssetDatabase.LoadAssetAtPath<GameObject>(expected);
            if (found && found.GetComponent<SparkProExecutive>()) return found;
            foreach (string id in AssetDatabase.FindAssets("SparkV5Pro t:Prefab"))
            {
                var path=AssetDatabase.GUIDToAssetPath(id);
                if (path.IndexOf("FlyingRobo",StringComparison.OrdinalIgnoreCase)>=0) continue;
                found=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (found && found.GetComponent<SparkProExecutive>() && found.GetComponent<SparkNativeWireDirector>()) return found;
            }
            return null;
        }
        private static Transform FindOriginalAnchor(SparkProCharacter character, Transform fallbackRoot, string name)
        {
            // SparkProCharacter keeps multiple LOD modelRoots. Bind to the FIRST rig,
            // exactly as GetAnchor(name) does at runtime, not a random duplicate wrist.
            var so = new SerializedObject(character);
            var roots = so.FindProperty("modelRoots");
            if (roots != null && roots.isArray && roots.arraySize > 0)
            {
                var first = roots.GetArrayElementAtIndex(0).objectReferenceValue as Transform;
                if (first)
                {
                    var result = FindExact(first, name);
                    if (result) return result;
                }
            }
            return FindExact(fallbackRoot, name);
        }
        private static Transform FindExact(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
#endif
