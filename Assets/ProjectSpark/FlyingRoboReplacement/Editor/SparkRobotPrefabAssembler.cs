#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectSpark.FlyingRoboReplacement.Editor
{
    [Serializable] internal sealed class RobotManifest
    {
        public int version;
        public string source;
        public string sourceSHA256;
        public RobotMeshData[] meshes;
        public RobotMaterialData[] materials;
    }
    [Serializable] internal sealed class RobotMeshData
    {
        public string name;
        public string file;
        public float[] position;
        public float[] rotation;
        public string material;
    }
    [Serializable] internal sealed class RobotMaterialData
    {
        public string name;
        public float[] baseColor;
        public float metallic;
        public float roughness;
        public float[] emissive;
        public bool doubleSided;
    }

    public static class SparkRobotPrefabAssembler
    {
        public const string Root = "Assets/ProjectSpark/FlyingRoboReplacement";
        private const string ModelAsset = Root + "/Generated/Spark_FlyingRobo_Visual.prefab";
        private const string ReplacementAsset = Root + "/Generated/Spark_FlyingRobo_STAGED_Replacement.prefab";
        internal static string LastAssemblyReport { get; private set; }

        [MenuItem("Project Spark/SUPER AI/Flying Robo Replacement/1 - BUILD REAL GLB MODEL PREFAB")]
        public static void BuildModel() => BuildModel(interactive: true);

        internal static bool BuildModel(bool interactive)
        {
            ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
            var manifestAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/ModelManifest.json");
            if (manifestAsset == null) { Debug.LogError("Flying Robo: ModelManifest.json not imported."); return false; }
            var manifest = JsonUtility.FromJson<RobotManifest>(manifestAsset.text);
            if (manifest == null || manifest.meshes == null || manifest.meshes.Length == 0)
            { Debug.LogError("Flying Robo: Invalid model manifest."); return false; }
            EnsureFolder(Root, "Generated");
            EnsureFolder(Root, "Materials");
            var materials = BuildMaterials(manifest.materials);
            var visorShader = Shader.Find("Project Spark/Flying Robo/Visor");
            var exhaustShader = Shader.Find("Project Spark/Flying Robo/Exhaust");
            if (!visorShader || !exhaustShader || ShaderUtil.ShaderHasError(visorShader) || ShaderUtil.ShaderHasError(exhaustShader))
            {
                LastAssemblyReport = "The URP visor or exhaust shader is missing or has compilation errors.";
                Debug.LogError(LastAssemblyReport);
                return false;
            }
            var displayMaterial = PresentationMaterial("Visor Display", visorShader);
            var exhaustMaterial = PresentationMaterial("Thruster Exhaust", exhaustShader);
            SetFinish(materials, "Ceramic_shell", new Color(.88f, .92f, .98f), .08f, .61f);
            SetFinish(materials, "Graphite_joint", new Color(.028f, .044f, .068f), .32f, .59f);
            SetFinish(materials, "Brushed_alloy", new Color(.48f, .57f, .68f), .74f, .66f);
            SetFinish(materials, "Fastener", new Color(.16f, .22f, .30f), .83f, .50f);
            SetFinish(materials, "Optical_lens", new Color(.034f, .026f, .11f), .42f, .79f, new Color(.055f, .009f, .16f));
            SetFinish(materials, "Accent_light", new Color(.08f, .56f, .88f), .18f, .63f, new Color(.033f, .65f, 1.22f));
            var root = new GameObject("Spark_FlyingRobo_Visual");
            var body = Child(root.transform, "Body_Visuals", Vector3.zero);
            var lGroup = Child(root.transform, "L_AdaptiveArm", Vector3.zero);
            var rGroup = Child(root.transform, "R_AdaptiveArm", Vector3.zero);
            var lSegments = new Transform[9];
            var rSegments = new Transform[9];
            var lFinger = new Transform[5];
            var rFinger = new Transform[5];
            var lookup = new Dictionary<string, RobotMeshData>(StringComparer.Ordinal);
            foreach (var m in manifest.meshes) if (m != null && !string.IsNullOrEmpty(m.name)) lookup[m.name] = m;
            Transform lShoulder = Child(lGroup, "L_Shoulder_Pivot", Position(lookup, "L_Shoulder_Socket"));
            Transform rShoulder = Child(rGroup, "R_Shoulder_Pivot", Position(lookup, "R_Shoulder_Socket"));
            for (int i = 0; i < 9; i++)
            {
                lSegments[i] = Child(lGroup, "L_ArmSegment_Pivot_" + i.ToString("00"), Position(lookup, "L_Arm_Core_" + i.ToString("00")));
                rSegments[i] = Child(rGroup, "R_ArmSegment_Pivot_" + i.ToString("00"), Position(lookup, "R_Arm_Core_" + i.ToString("00")));
            }
            Transform lHand = Child(lGroup, "L_NativeHand_VisualPivot", Position(lookup, "L_Hand_Palm_Core"));
            Transform rHand = Child(rGroup, "R_NativeHand_VisualPivot", Position(lookup, "R_Hand_Palm_Core"));
            for (int i = 0; i < 5; i++)
            {
                string part = i < 4 ? "Finger_" + (i + 1) : "Thumb";
                lFinger[i] = Child(lHand, "L_" + part + "_BendPivot", Position(lookup, "L_" + part + "_Joint_0"));
                rFinger[i] = Child(rHand, "R_" + part + "_BendPivot", Position(lookup, "R_" + part + "_Joint_0"));
            }
            int built = 0, missing = 0;
            foreach (var mesh in manifest.meshes)
            {
                if (mesh == null || string.IsNullOrEmpty(mesh.name)) continue;
                string path = Root + "/" + mesh.file;
                var obj = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var mf = obj != null ? obj.GetComponentInChildren<MeshFilter>(true) : null;
                if (mf == null || mf.sharedMesh == null) { missing++; continue; }
                var parent = mesh.name.StartsWith("L_Shoulder_", StringComparison.Ordinal) ? lShoulder :
                    mesh.name.StartsWith("R_Shoulder_", StringComparison.Ordinal) ? rShoulder :
                    FindParent(mesh.name, body, lGroup, rGroup, lSegments, rSegments, lHand, rHand, lFinger, rFinger);
                var child = Child(parent, mesh.name, Vector3.zero);
                child.position = ReadPos(mesh.position);
                child.rotation = ReadRot(mesh.rotation);
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var mr = child.gameObject.AddComponent<MeshRenderer>();
                Material mat;
                if (mesh.name == "Face_Visor_Neutral") mr.sharedMaterial = displayMaterial;
                else if (mesh.name.EndsWith("_Shoulder_Hub_Insert", StringComparison.Ordinal)) mr.sharedMaterial = materials["Accent_light"];
                else if (materials.TryGetValue(mesh.material ?? "", out mat)) mr.sharedMaterial = mat;
                built++;
            }
            var rig = root.AddComponent<SparkRobotVisualRig>();
            rig.ConfigureModel(lShoulder, rShoulder, lSegments, rSegments, lHand, rHand, lFinger, rFinger);
            var lContact = Contact(lHand, lFinger, "L");
            var rContact = Contact(rHand, rFinger, "R");
            var display = body.Find("Face_Visor_Neutral");
            var emitter = body.Find("Thruster_Emitter");
            var plumes = emitter ? BuildExhaust(body, emitter.localPosition, exhaustMaterial) : null;
            rig.ConfigurePresentation(lContact, rContact, display ? display.GetComponent<Renderer>() : null,
                emitter ? emitter.GetComponent<Renderer>() : null, plumes);
            bool valid = missing == 0 && rig.HasCompleteModel;
            var saved = valid ? PrefabUtility.SaveAsPrefabAsset(root, ModelAsset) : null;
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (interactive) Selection.activeObject = saved;
            LastAssemblyReport = $"Imported meshes {built}/{manifest.meshes.Length}, missing {missing}, rig complete {valid}. {ModelAsset}";
            Debug.Log("Flying Robo: " + LastAssemblyReport);
            if (!valid && interactive) EditorUtility.DisplayDialog("Flying Robo: Import incomplete", LastAssemblyReport, "OK");
            return saved;
        }

        private static Transform Contact(Transform hand, Transform[] fingers, string side)
        {
            var index = fingers[0].Find(side + "_Finger_1_Tip");
            var thumb = fingers[4].Find(side + "_Thumb_Tip");
            return index && thumb ? Child(hand, side + "_Visual_Pinch", (index.position + thumb.position) * .5f) : null;
        }

        private static Renderer[] BuildExhaust(Transform body, Vector3 nozzle, Material material)
        {
            const float plumeLength = .18f;
            var layers = new Renderer[2];
            for (int i = 0; i < layers.Length; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.name = "Thruster_Exhaust_Light_" + (i + 1);
                quad.transform.SetParent(body, false);
                quad.transform.SetLocalPositionAndRotation(nozzle - Vector3.up * (plumeLength * .5f), Quaternion.Euler(0f, 45f + i * 90f, 0f));
                quad.transform.localScale = new Vector3(.105f, plumeLength, 1f);
                var renderer = quad.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                layers[i] = renderer;
            }
            return layers;
        }

        [MenuItem("Project Spark/SUPER AI/Flying Robo Replacement/2 - STAGE REPLACEMENT OF SELECTED SPARK (SAFE)")]
        public static void StageReplacement()
        {
            ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
            var original = Selection.activeGameObject;
            if (original == null) { EditorUtility.DisplayDialog("Select Spark", "Select the existing Spark character prefab or scene GameObject in the Project/Hierarchy window.", "OK"); return; }
            if (original.GetComponentInChildren<SparkRobotVisualRig>(true) != null)
            { EditorUtility.DisplayDialog("Already staged", "Selection already contains the new Flying Robo visual rig. No duplicate was created.", "OK"); return; }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelAsset);
            if (model == null) { EditorUtility.DisplayDialog("Missing visual prefab", "First run menu item 1 to build the real GLB model.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Create safe staged replacement", "Creates a NEW prefab. Your selected Spark prefab/scene is NOT overwritten. Native hands and AI components remain as they are. You will need to bind the two native hand references and test in Play Mode before hiding any old visuals.", "Create staged prefab", "Cancel")) return;
            EnsureFolder(Root, "Generated");
            var clone = UnityEngine.Object.Instantiate(original);
            clone.name = "Spark_FlyingRobo_STAGED_Replacement";
            clone.SetActive(true);
            // We deliberately do not auto-hide the old character: only a verified native-hand binding permits that.
            var child = (GameObject)PrefabUtility.InstantiatePrefab(model);
            if (child == null) child = UnityEngine.Object.Instantiate(model);
            child.name = "FlyingRobo_NewVisual";
            child.transform.SetParent(clone.transform, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            var bridge = clone.GetComponent<SparkRobotReplacementBridge>();
            if (bridge == null) bridge = clone.AddComponent<SparkRobotReplacementBridge>();
            var newRig = child.GetComponent<SparkRobotVisualRig>();
            bridge.Configure(newRig, null, null);
            var staged = PrefabUtility.SaveAsPrefabAsset(clone, ReplacementAsset);
            UnityEngine.Object.DestroyImmediate(clone);
            Selection.activeObject = staged;
            EditorGUIUtility.PingObject(staged);
            Debug.Log("Flying Robo: staged replacement saved without modifying original prefab. Bind native hands manually in SparkRobotReplacementBridge: " + ReplacementAsset);
        }

        [MenuItem("Project Spark/SUPER AI/Flying Robo Replacement/3 - AUDIT SELECTED REPLACEMENT")]
        public static void Audit()
        {
            var go = Selection.activeGameObject;
            if (go == null) { Debug.LogWarning("Flying Robo: select a staged prefab or scene instance."); return; }
            var visual = go.GetComponentInChildren<SparkRobotVisualRig>(true);
            var bridge = go.GetComponent<SparkRobotReplacementBridge>();
            Debug.Log("Flying Robo audit: visual=" + (visual != null) + "; bridge=" + (bridge != null) + "; native hands bound=" + (bridge != null && bridge.ReadyForVisualReplacement) + ". This is not native tool or Unity Play Mode certification.", go);
        }

        private static Dictionary<string,Material> BuildMaterials(RobotMaterialData[] specs)
        {
            var result = new Dictionary<string,Material>(StringComparer.Ordinal);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            foreach (var data in specs)
            {
                if (data == null || string.IsNullOrEmpty(data.name)) continue;
                string path = Root + "/Materials/" + data.name + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    mat.name = data.name;
                    AssetDatabase.CreateAsset(mat, path);
                    Color baseColor = ReadColor(data.baseColor);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", data.metallic);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f - data.roughness);
                    Color emission = ReadColor3(data.emissive);
                    if (mat.HasProperty("_EmissionColor") && emission.maxColorComponent > 0.001f)
                    { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission); }
                    EditorUtility.SetDirty(mat);
                }
                result[data.name] = mat;
            }
            return result;
        }

        private static Material PresentationMaterial(string name, Shader shader)
        {
            string path = Root + "/Generated/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static void SetFinish(Dictionary<string, Material> materials, string key, Color color, float metallic, float smoothness, Color emission = default)
        {
            var material = PresentationMaterial(key.Replace('_', ' ') + " Finish", materials[key].shader);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(material);
            materials[key] = material;
        }
        private static Transform FindParent(string name, Transform body, Transform left, Transform right, Transform[] lSegments, Transform[] rSegments, Transform lHand, Transform rHand, Transform[] lFingers, Transform[] rFingers)
        {
            if (!name.StartsWith("L_", StringComparison.Ordinal) && !name.StartsWith("R_", StringComparison.Ordinal)) return body;
            bool isLeft = name[0] == 'L';
            var arm = isLeft ? left : right;
            var hand = isLeft ? lHand : rHand;
            var segments = isLeft ? lSegments : rSegments;
            var fingers = isLeft ? lFingers : rFingers;
            int segmentIdx = -1;
            if (name.Contains("_Arm_Joint_") || name.Contains("_Arm_Core_") || name.Contains("_Arm_Armor_"))
            {
                int pos = name.LastIndexOf('_');
                int parsed;
                if (pos >= 0 && int.TryParse(name.Substring(pos + 1), out parsed)) segmentIdx = parsed;
            }
            if (name.Contains("_Arm_Cuff_"))
            {
                int pos = name.LastIndexOf('_');
                int parsed;
                if (pos >= 0 && int.TryParse(name.Substring(pos + 1), out parsed)) segmentIdx = parsed;
            }
            if (segmentIdx >= 0 && segmentIdx < segments.Length) return segments[segmentIdx];
            if (name.Contains("_Finger_") || name.Contains("_Thumb_"))
            {
                int index = 4;
                int p = name.IndexOf("_Finger_", StringComparison.Ordinal);
                if (p >= 0)
                {
                    int n;
                    if (int.TryParse(name.Substring(p + 8, 1), out n)) index = n - 1;
                }
                if (index >= 0 && index < fingers.Length) return fingers[index];
            }
            if (name.Contains("_Hand_") || name.Contains("_Wrist_")) return hand;
            return arm;
        }
        private static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
        }
        private static Transform Child(Transform parent, string name, Vector3 worldPosition)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.position = worldPosition;
            t.localRotation = Quaternion.identity;
            return t;
        }
        private static Vector3 Position(Dictionary<string, RobotMeshData> lookup, string name)
        {
            RobotMeshData data;
            return lookup.TryGetValue(name, out data) ? ReadPos(data.position) : Vector3.zero;
        }
        private static Vector3 ReadPos(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        private static Quaternion ReadRot(float[] a) => a != null && a.Length >= 4 ? new Quaternion(a[0],a[1],a[2],a[3]) : Quaternion.identity;
        private static Color ReadColor(float[] a) => a != null && a.Length >= 4 ? new Color(a[0],a[1],a[2],a[3]) : Color.white;
        private static Color ReadColor3(float[] a) => a != null && a.Length >= 3 ? new Color(a[0],a[1],a[2]) : Color.black;
    }
}
#endif
