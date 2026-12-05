#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.SparkV5.Pro.Editor;
using ProjectSpark.Gameplay;
using Debug = UnityEngine.Debug;

namespace ProjectSpark.FinalCharacter.Editor
{
    [InitializeOnLoad]
    internal static class SparkFinalLaboratory
    {
        private const string ScenePath = "Assets/Spark_Final_Animation_Test.unity";
        private const string Folder = "Reports/Spark_Final_Character/Final_Certification";
        private const string SourceSwitch = "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Chapter_03/Level_21_Layout/Level_21_Layout.prefab";
        private const string Request = "Logs/SparkFinalLaboratory.request";
        private const string Session = "ProjectSpark.FinalCharacter.Laboratory.Certification";
        private const string PriorScene = Session + ".priorScene";
        private static double nextRequestPoll;

        static SparkFinalLaboratory()
        {
            EditorApplication.update += ReadRequest;
            EditorApplication.playModeStateChanged += PlayModeState;
        }

        private static void ReadRequest()
        {
            if (EditorApplication.timeSinceStartup < nextRequestPoll) return;
            nextRequestPoll = EditorApplication.timeSinceStartup + 1;
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Request)) return;
            string operation = File.ReadAllText(Request).Trim();
            if (operation is not ("certify" or "advanced" or "face" or "palms" or "fit-face" or "film")) return;
            File.Delete(Request);
            try { BeginCertification(operation); }
            catch (Exception e)
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Folder + "/Latest_Setup_Error.txt", e.ToString());
                Debug.LogException(e);
            }
        }

        [MenuItem("Project Spark/Final Character/14 Set up isolated animation laboratory")]
        private static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before setup.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var characters = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<SparkFinalRig>(true)).ToArray();
            if (characters.Length != 1 || !SparkFinalValidation.Check(characters[0], false))
                throw new InvalidOperationException("The isolated scene must contain the two mapped original hands on one final pilot.");
            var rig = characters[0];
            var existing = scene.GetRootGameObjects().Select(o => o.GetComponent<SparkFinalAnimationLab>()).Where(x => x).ToArray();
            if (existing.Length > 1) throw new InvalidOperationException("Duplicate isolated laboratory roots need manual reconciliation.");
            if (existing.Length == 1 && existing[0].presentationRevision == 4 && existing[0].isolatedLever) return;
            string backup = Folder + "/Backups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(backup);
            File.Copy(ScenePath, backup + "/Spark_Final_Animation_Test.unity.bak");
            if (existing.Length == 1)
            {
                if (existing[0].presentationRevision == 0) SetPresentation(existing[0]);
                BindSwitchFixture(existing[0]);
                Save();
                return;
            }

            var root = new GameObject("Spark Animation Laboratory");
            Undo.RegisterCreatedObjectUndo(root, "Create isolated Spark laboratory");
            var lab = root.AddComponent<SparkFinalAnimationLab>();
            lab.rig = rig;
            lab.observationCamera = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Camera>(true))
                .FirstOrDefault(c => c.CompareTag("MainCamera"));
            if (!lab.observationCamera) throw new InvalidOperationException("A Main Camera is required in the existing scene.");
            var baseTransform = rig.visualRoot;
            Vector3 up = baseTransform.up;
            Vector3 front = rig.face.display.transform.forward;
            Vector3 center = rig.body.position;
            var shell = rig.body.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.name == "Circle");
            if (!shell) throw new InvalidOperationException("Original FBX shell is missing.");
            center = shell.bounds.center;
            float radius = Mathf.Max(shell.bounds.extents.magnitude, .15f);
            lab.fullView = CameraPose(root.transform, "Full character", center, center + front * (5.0f * radius) +
                up * radius * .8f + baseTransform.right * radius * .75f);
            lab.faceView = CameraPose(root.transform, "Face close-up", rig.face.display.bounds.center,
                rig.face.display.bounds.center + front * 2.05f * radius + up * .07f * radius);
            lab.leftView = HandCamera(rig.left, "Left hand");
            lab.rightView = HandCamera(rig.right, "Right hand");
            lab.leftContact = Contact(rig.left, true);
            lab.rightContact = Contact(rig.right, false);

            Vector3 tableCenter = (lab.leftContact.item.position + lab.rightContact.item.position) * .5f -
                up * (radius * .64f);
            tableCenter += front * radius * .36f;
            var table = Box(root.transform, "Insulated workbench", tableCenter,
                new Vector3(radius * 3.7f, radius * .25f, radius * 1.75f), new Color(.10f, .18f, .23f));
            table.transform.rotation = Quaternion.LookRotation(front, up);
            Box(root.transform, "Laboratory floor", tableCenter - up * radius * 1.15f,
                new Vector3(radius * 16, radius * .12f, radius * 12), new Color(.12f, .16f, .22f));
            SetPresentation(lab);
            BindSwitchFixture(lab);
            Save();

            void Save()
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save the isolated animation scene.");
            }

            Transform HandCamera(SparkFinalRig.Arm arm, string name)
            {
                Vector3 grip = (arm.thumbTip.position + arm.indexTip.position) * .5f;
                Vector3 side = Vector3.ProjectOnPlane(grip - center, up).normalized;
                Vector3 aim = grip + front * radius * .18f;
                return CameraPose(root.transform, name, aim, aim + front * radius * 2.25f + side * radius * 1.05f + up * radius * .65f);
            }

            SparkFinalContactFixture Contact(SparkFinalRig.Arm arm, bool left)
            {
                var holder = new GameObject(left ? "Left isolated contact fixture" : "Right isolated contact fixture");
                holder.transform.SetParent(root.transform);
                var fixture = holder.AddComponent<SparkFinalContactFixture>();
                fixture.rig = rig;
                fixture.left = left;
                Vector3 thumb = arm.thumbTip.position, index = arm.indexTip.position;
                Vector3 between = index - thumb;
                float aperture = between.magnitude;
                float pitch = arm.pitch * Mathf.Abs(baseTransform.lossyScale.x);
                Vector3 direction = Vector3.ProjectOnPlane(arm.hand.position - arm.shoulder.position, up).normalized;
                Vector3 position = (thumb + index) * .5f + direction * pitch * .6f;
                float width = Mathf.Clamp(aperture * .78f, pitch * .12f, pitch * .7f);
                var prop = Box(holder.transform, "Collider-backed terminal block (isolated)", position,
                    new Vector3(width, width * .72f, width * 1.15f), new Color(.04f, .48f, .45f));
                Vector3 primary = between.normalized;
                Vector3 normal = Vector3.Cross(primary, up).normalized;
                if (normal.sqrMagnitude > .5f) prop.transform.rotation = Quaternion.LookRotation(normal, Vector3.Cross(normal, primary));
                var rb = prop.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.isKinematic = true;
                fixture.item = rb;
                fixture.destination = new GameObject("Placement alignment").transform;
                fixture.destination.SetParent(holder.transform);
                fixture.destination.SetPositionAndRotation(position + front * pitch * 1.25f,
                    Quaternion.AngleAxis(35f, up) * prop.transform.rotation);
                fixture.lift = pitch * .65f;
                fixture.tolerance = Mathf.Clamp(pitch * .12f, .002f, .009f);
                return fixture;
            }
        }

        private static void BindSwitchFixture(SparkFinalAnimationLab lab)
        {
            if (!lab.isolatedLever)
            {
                var layout = AssetDatabase.LoadAssetAtPath<GameObject>(SourceSwitch);
                var authored = layout ? layout.GetComponentsInChildren<SwitchLeverController>(true)
                    .FirstOrDefault(lever => lever.name == "Power_Switch" && lever.Switch &&
                        lever.LeverTransform && lever.LeverTransform.IsChildOf(lever.transform)) : null;
                if (!authored) throw new InvalidOperationException("The authored Level 21 switch and its original lever were not found.");
                var copy = UnityEngine.Object.Instantiate(authored.gameObject, lab.transform);
                Undo.RegisterCreatedObjectUndo(copy, "Add unpowered original switch fixture");
                copy.name = "Unpowered Project Spark switch";
                var lever = copy.GetComponent<SwitchLeverController>();
                if (!lever.TryGetPressPoint(out var contact)) throw new InvalidOperationException("The copied lever has no authored press surface.");
                var rig = lab.rig;
                var arm = rig.right;
                var front = rig.face.display.transform.forward;
                var up = rig.visualRoot.up;
                var lateral = Vector3.ProjectOnPlane(arm.shoulder.position - rig.body.position, up).normalized;
                float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                var target = arm.indexTip.position + front * pitch * 1.6f + lateral * pitch * .68f - up * pitch * .2f;
                copy.transform.SetPositionAndRotation(target, Quaternion.LookRotation(-front, up));
                copy.transform.localScale = Vector3.one * 1.15f;
                copy.transform.position += target - lever.LeverTransform.TransformPoint(contact);
                Undo.RecordObject(lab, "Bind isolated original switch");
                lab.isolatedLever = lever;
            }
            if (!lab.transform.Find("Switch mounting base"))
            {
                var socket = lab.isolatedLever.GetComponent<BoxCollider>();
                var bench = lab.transform.Find("Insulated workbench");
                if (socket && bench)
                {
                    var bounds = socket.bounds;
                    float top = bench.position.y + bench.localScale.y * .5f;
                    float height = Mathf.Max(.008f, bounds.min.y - top);
                    Vector3 center = bounds.center;
                    center.y = top + height * .5f;
                    var basePlate = Box(lab.transform, "Switch mounting base", center,
                        new Vector3(bounds.size.x * .68f, height, bounds.size.z * .68f), Color.white);
                    basePlate.GetComponent<Renderer>().SetPropertyBlock(null);
                    basePlate.GetComponent<Renderer>().sharedMaterial = LaboratoryMaterial("Frame", new Color(.035f, .08f, .12f), .42f);
                }
            }
            if (lab.presentationRevision < 4)
            {
                // Move the entire switch station outside the right-hand transfer corridor.
                var mount = lab.transform.Find("Switch mounting base");
                var arm = lab.rig.right;
                var side = Vector3.ProjectOnPlane(arm.shoulder.position - lab.rig.body.position, lab.rig.visualRoot.up).normalized;
                Vector3 offset = side * (arm.pitch * Mathf.Abs(lab.rig.visualRoot.lossyScale.x) * 1.8f);
                Undo.RecordObject(lab.isolatedLever.transform, "Separate switch and transfer fixtures");
                lab.isolatedLever.transform.position += offset;
                if (mount)
                {
                    Undo.RecordObject(mount, "Move the matching switch base");
                    mount.position += offset;
                }
            }
            lab.presentationRevision = 4;
            EditorUtility.SetDirty(lab);
        }

        private static void SetPresentation(SparkFinalAnimationLab lab)
        {
            var root = lab.transform;
            var rig = lab.rig;
            var shell = rig.body.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Circle");
            var bounds = shell.bounds;
            float radius = Mathf.Max(bounds.extents.magnitude, .15f);
            Vector3 up = rig.visualRoot.up, front = rig.face.display.transform.forward;
            Vector3 side = Vector3.Cross(up, front).normalized;
            var bench = root.Find("Insulated workbench");
            var floor = root.Find("Laboratory floor");
            if (!bench || !floor) throw new InvalidOperationException("Saved laboratory is missing its generated work surfaces.");
            Undo.RecordObjects(new UnityEngine.Object[] { lab, bench.GetComponent<Renderer>(), floor.GetComponent<Renderer>(),
                lab.observationCamera, lab.observationCamera.transform, lab.fullView, lab.leftView, lab.rightView }, "Refine animation laboratory staging");
            var surface = LaboratoryMaterial("Bench", new Color(.065f, .15f, .19f), .38f);
            var metal = LaboratoryMaterial("Frame", new Color(.035f, .08f, .12f), .42f);
            var floorMaterial = LaboratoryMaterial("Floor", new Color(.035f, .045f, .066f), .22f);
            var rubber = LaboratoryMaterial("Mat", new Color(.05f, .23f, .23f), .25f);
            var terminals = LaboratoryMaterial("Fixture", new Color(.07f, .47f, .41f), .35f);
            bench.GetComponent<Renderer>().sharedMaterial = surface;
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            float height = bench.position.y - floor.position.y;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = bench.position + side * (i < 2 ? -1 : 1) * radius * 1.55f +
                    front * (i % 2 == 0 ? -1 : 1) * radius * .63f - up * height * .5f;
                StageBox("Bench frame " + (i + 1), corner, new Vector3(radius * .16f, height, radius * .16f), metal);
            }
            var mat = StageBox("Antistatic work mat", bench.position + up * radius * .132f,
                new Vector3(radius * 3.4f, radius * .016f, radius * 1.54f), rubber);
            mat.transform.rotation = bench.rotation;
            foreach (var fixture in new[] { lab.leftContact, lab.rightContact })
            {
                var renderer = fixture.item.GetComponent<Renderer>();
                Undo.RecordObject(renderer, "Apply isolated fixture material");
                renderer.sharedMaterial = terminals;
                // Mounting stands are presentation only. The isolated prop collider remains the contact surface.
                float benchTop = bench.position.y + bench.localScale.y * .5f;
                var prop = fixture.item.GetComponent<Collider>().bounds;
                StagingMount(fixture.left ? "Left loading stand" : "Right loading stand", prop.center, prop.min.y);
                StagingMount(fixture.left ? "Left alignment stand" : "Right alignment stand", fixture.destination.position,
                    fixture.destination.position.y - prop.extents.y);

                void StagingMount(string name, Vector3 p, float top)
                {
                    float h = Mathf.Max(.005f, top - benchTop);
                    p.y = benchTop + h * .5f;
                    var stand = StageBox(name, p, new Vector3(prop.size.x * .7f, h, prop.size.z * .7f), metal);
                    var collider = stand.GetComponent<Collider>();
                    if (collider) Undo.DestroyObjectImmediate(collider);
                }
            }
            Vector3 focus = bounds.center - up * radius * .40f;
            lab.fullView.SetPositionAndRotation(focus + front * radius * 3.65f + up * radius * .46f + side * radius * .5f,
                Quaternion.LookRotation(-front * 3.65f - up * .46f - side * .5f, up));
            FrameHand(lab.leftView, rig.left);
            FrameHand(lab.rightView, rig.right);
            lab.observationCamera.clearFlags = CameraClearFlags.SolidColor;
            lab.observationCamera.backgroundColor = new Color(.019f, .045f, .078f);
            AddLight("Cool fill", focus + side * radius * 2.2f + up * radius * 1.6f + front * radius * 2.0f,
                new Color(.52f, .77f, 1f), 2.1f);
            AddLight("Warm rim", focus - side * radius * 2f + up * radius * 2f - front * radius,
                new Color(1f, .74f, .51f), 1.75f);
            lab.View(0, true);
            lab.presentationRevision = 1;
            EditorUtility.SetDirty(lab);

            void FrameHand(Transform view, SparkFinalRig.Arm arm)
            {
                Vector3 grip = (arm.thumbTip.position + arm.indexTip.position) * .5f;
                Vector3 lateral = Vector3.ProjectOnPlane(grip - bounds.center, up).normalized;
                Vector3 aim = grip + lateral * radius * .14f - up * radius * .14f;
                Vector3 pos = aim + front * radius * 1.52f + lateral * radius * .43f + up * radius * .18f;
                view.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos, up));
            }
            GameObject StageBox(string name, Vector3 position, Vector3 size, Material material)
            {
                var child = root.Find(name);
                var box = child ? child.gameObject : Box(root, name, position, size, Color.white);
                box.GetComponent<Renderer>().sharedMaterial = material;
                box.GetComponent<Renderer>().SetPropertyBlock(null);
                return box;
            }
            void AddLight(string name, Vector3 position, Color color, float intensity)
            {
                var node = root.Find(name);
                if (!node)
                {
                    node = new GameObject(name).transform;
                    node.SetParent(root);
                    Undo.RegisterCreatedObjectUndo(node.gameObject, "Add isolated laboratory light");
                }
                var light = node.GetComponent<Light>();
                if (!light) light = node.gameObject.AddComponent<Light>();
                node.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position, up));
                light.type = LightType.Spot;
                light.color = color;
                light.intensity = intensity;
                light.spotAngle = 74f;
                light.range = radius * 7f;
                light.shadows = LightShadows.None;
            }
        }

        private static Material LaboratoryMaterial(string name, Color color, float smoothness)
        {
            const string directory = "Assets/ProjectSpark/FinalCharacter/Generated/Laboratory";
            string path = directory + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            if (!AssetDatabase.IsValidFolder(directory))
                AssetDatabase.CreateFolder("Assets/ProjectSpark/FinalCharacter/Generated", "Laboratory");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader is unavailable.");
            material = new Material(shader) { name = "Laboratory " + name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Box(Transform parent, string name, Vector3 position, Vector3 dimensions, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Create isolated laboratory surface");
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            go.transform.localScale = dimensions;
            var renderer = go.GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return go;
        }

        private static Transform CameraPose(Transform parent, string name, Vector3 look, Vector3 position)
        {
            var pose = new GameObject(name).transform;
            pose.SetParent(parent);
            pose.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));
            return pose;
        }

        [MenuItem("Project Spark/Final Character/15 Certify isolated animation laboratory")]
        private static void Certify() => BeginCertification("certify");

        [MenuItem("Project Spark/Final Character/18 Verify left reach and concurrent original hands")]
        private static void Advanced() => BeginCertification("advanced");

        [MenuItem("Project Spark/Final Character/19 Verify visor and speech")]
        private static void Visor() => BeginCertification("face");

        [MenuItem("Project Spark/Final Character/28 Refit curved visor and verify")]
        private static void FitVisor() => BeginCertification("fit-face");

        [MenuItem("Project Spark/Final Character/29 Record animation and shared handling")]
        private static void Film() => BeginCertification("film");

        [MenuItem("Project Spark/Final Character/27 Record original palm rotation")]
        private static void Palms() => BeginCertification("palms");

        private static void BeginCertification(string operation)
        {
            Setup();
            if (SceneManager.GetActiveScene().path != ScenePath) return;
            if (operation == "fit-face")
            {
                var lab = UnityEngine.Object.FindFirstObjectByType<SparkFinalAnimationLab>();
                RefitFaceSurface(lab.rig);
                operation = "face";
            }
            SessionState.SetString(PriorScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetString(Session + ".operation", operation);
            SessionState.SetBool(Session, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.EnterPlaymode();
        }

        private static void RefitFaceSurface(SparkFinalRig rig)
        {
            var display = rig.face.display.GetComponent<MeshFilter>();
            var current = display.sharedMesh;
            string path = AssetDatabase.GetAssetPath(current);
            if (path != "Assets/ProjectSpark/FinalCharacter/Generated/FaceSurface.asset")
                throw new InvalidOperationException("The active character must use the shared final visor mesh.");
            var shell = rig.body.GetComponentsInChildren<MeshRenderer>(true).Single(renderer => renderer.name == "Circle");
            var next = SparkFinalMigration.ProjectFaceSurface(shell, display.transform);
            try
            {
                Bounds previous = current.bounds;
                Bounds revised = next.bounds;
                string backup = Path.Combine(Folder, "Backups", "FaceSurface_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(backup);
                File.Copy(path, Path.Combine(backup, "FaceSurface.asset"));
                File.Copy(path + ".meta", Path.Combine(backup, "FaceSurface.asset.meta"));
                Undo.RegisterCompleteObjectUndo(current, "Refit Spark's curved visor");
                current.Clear();
                current.vertices = next.vertices;
                current.uv = next.uv;
                current.triangles = next.triangles;
                current.normals = next.normals;
                current.bounds = revised;
                EditorUtility.SetDirty(current);
                AssetDatabase.SaveAssetIfDirty(current);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                File.WriteAllLines(Path.Combine(Folder, "Latest_Visor_Mesh_Fit.txt"), new[]
                {
                    $"Shared mesh {AssetDatabase.AssetPathToGUID(path)}. Backup: {backup}",
                    $"Width {previous.size.x:F4} → {revised.size.x:F4}, height {previous.size.y:F4} → {revised.size.y:F4}.",
                    $"Vertical center {previous.center.y:F4} → {revised.center.y:F4}. Projected shell samples: {current.vertexCount}."
                });
            }
            finally { UnityEngine.Object.DestroyImmediate(next); }
        }

        private static void PlayModeState(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Session, false)) return;
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(PriorScene, ""));
                SessionState.SetBool(Session, false);
                SessionState.EraseString(Session + ".operation");
            }
            else if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (SceneManager.GetActiveScene().path == ScenePath &&
                    UnityEngine.Object.FindFirstObjectByType<SparkFinalAnimationLab>() is { } lab)
                    lab.StartCoroutine(SessionState.GetString(Session + ".operation", "") switch
                    {
                        "advanced" => VerifyAdvanced(lab),
                        "face" => VerifyVisor(lab),
                        "palms" => VerifyPalms(lab),
                        "film" => RecordAnimation(lab),
                        _ => Verify(lab),
                    });
                else
                {
                    EditorApplication.ExitPlaymode();
                    Debug.LogError("Isolated animation laboratory was not loaded.");
                }
            }
        }

        private static IEnumerator RecordAnimation(SparkFinalAnimationLab lab)
        {
            string run = Folder + "/Animation_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            var rig = lab.rig;
            var character = rig.character;
            Transform initialFocus = character.FocusTarget;
            var camera = lab.observationCamera;
            RenderTexture original = camera.targetTexture;
            var frame = new RenderTexture(960, 540, 24);
            frame.Create();
            camera.targetTexture = frame;
            var notes = new List<string> { "Final character animation and shared-module Play Mode fixture" };
            string video = Path.Combine(run, "Animation-and-shared-handling");
            try
            {
                using var film = new SparkNativeCableVisualCapture.MotionRecording("Final Spark animation", video, frame, capFrameRate: true);
                lab.View(0, true);
                character.SetState(SparkState.Idle);
                yield return new WaitForSecondsRealtime(.8f);
                character.PlayGesture(SparkGesture.Wave, 1.55f);
                yield return new WaitForSecondsRealtime(1.65f);
                if (character.TryGetComponent(out SparkProExecutive executive))
                    executive.PublishScheduledWireNarration("Hello. Watch how I prepare my hands before I reach for a component.", true);
                lab.View(3);
                yield return new WaitForSecondsRealtime(1.1f);
                character.SetState(SparkState.Teaching);
                if (lab.isolatedLever) character.PointAt(lab.isolatedLever.transform, false, 1.4f);
                lab.View(0);
                yield return new WaitForSecondsRealtime(1.45f);
                character.ClearGesture();
                character.FocusOn(initialFocus);
                character.SetState(SparkState.Idle);

                foreach (bool left in new[] { true, false })
                {
                    var arm = rig.GetArm(left);
                    Vector3 rest = arm.hand.position;
                    Quaternion wrist = arm.hand.rotation;
                    float yaw = left ? -38f : 38f;
                    var direction = (rest - arm.shoulder.position).normalized;
                    var view = left ? lab.leftView : lab.rightView;
                    var savedView = new Pose(view.position, view.rotation);
                    lab.View(left ? 1 : 2);
                    rig.PreviewPose(left, SparkFinalRig.HandPose.Present);
                    rig.SetManualTarget(left, rest + direction * .10f, Quaternion.AngleAxis(yaw, rig.visualRoot.up) * wrist);
                    yield return Follow(.70f);
                    rig.SetManualTarget(left, rest + direction * .13f, Quaternion.AngleAxis(63f, rig.visualRoot.right) * wrist);
                    rig.PreviewPose(left, SparkFinalRig.HandPose.Open);
                    foreach (var joint in arm.joints) joint.manualSpread = 0f;
                    yield return Follow(.62f);
                    for (int digit = 1; digit <= 4; digit++)
                    {
                        foreach (var joint in arm.joints) joint.manualCurl = joint.finger == digit ? .40f : 0f;
                        yield return Follow(.39f);
                    }
                    rig.PreviewPose(left, SparkFinalRig.HandPose.Pinch);
                    yield return Follow(.58f);
                    lab.View(0);
                    view.SetPositionAndRotation(savedView.position, savedView.rotation);
                    rig.SetManualTarget(left, rest + direction * .58f, wrist);
                    yield return new WaitForSecondsRealtime(1.0f);
                    rig.ResetManual();
                    yield return new WaitForSecondsRealtime(1.35f);

                    IEnumerator Follow(float duration)
                    {
                        float end = Time.unscaledTime + duration;
                        while (Time.unscaledTime < end)
                        {
                            Vector3 target = Vector3.Lerp(arm.hand.position, (arm.indexTip.position + arm.thumbTip.position) * .5f, .55f);
                            Vector3 up = rig.visualRoot.up;
                            Vector3 position = target + rig.face.display.transform.forward * .89f + up * .24f +
                                rig.visualRoot.right * (left ? -.26f : .26f);
                            view.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, up));
                            yield return null;
                        }
                    }
                }

                bool started = lab.StartSharedContact();
                bool bothHeld = false;
                float deadline = Time.realtimeSinceStartup + 50f;
                while (lab.SharedRunning && Time.realtimeSinceStartup < deadline)
                {
                    bothHeld |= lab.SharedBothHolding;
                    yield return null;
                }
                notes.Add($"{(started && bothHeld && lab.SharedPassed ? "PASS" : "FAIL")} Same module, simultaneous opposing grips, supported left release and final right release. {lab.Status}.");
                if (lab.SharedRunning) lab.Stop();
                yield return new WaitForSecondsRealtime(.8f);
                if (lab.SharedPassed && lab.StartSharedContact())
                {
                    deadline = Time.realtimeSinceStartup + 20f;
                    while (lab.SharedRunning && !lab.SharedBothHolding && Time.realtimeSinceStartup < deadline) yield return null;
                    bool inCustody = lab.SharedBothHolding;
                    Vector3 before = lab.SharedItem.position;
                    character.SetWarning(true);
                    lab.Stop();
                    yield return new WaitForSecondsRealtime(.32f);
                    float drift = Vector3.Distance(before, lab.SharedItem.position);
                    notes.Add($"{(inCustody && !lab.SharedRunning && !rig.manualPreview && drift < .004f ? "PASS" : "FAIL")} Warning cancellation during dual custody. Module drift {drift:F4} m.");
                }
                character.SetWarning(false);
                character.SetState(SparkState.Idle);
                lab.View(3);
                yield return new WaitForSecondsRealtime(1.15f);
                notes.Add($"{(!rig.manualPreview && !lab.SharedRunning ? "PASS" : "FAIL")} Returned to the native idle pose.");
                Capture(lab, run, "Idle-after-review", 0);
            }
            finally
            {
                lab.Stop();
                character.SetWarning(false);
                character.FocusOn(initialFocus);
                camera.targetTexture = original;
                frame.Release();
                UnityEngine.Object.Destroy(frame);
                File.WriteAllLines(Path.Combine(run, "Verification.txt"), notes);
                File.WriteAllText(Path.Combine(Folder, "Latest_Animation.txt"), run);
            }
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator VerifyPalms(SparkFinalAnimationLab lab)
        {
            string run = Folder + "/Palms_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            var rig = lab.rig;
            rig.character.SetState(SparkState.Idle);
            yield return new WaitForSecondsRealtime(.6f);
            var log = new List<string> { "Continuous original hand and visor motion in the isolated Unity laboratory." };
            int legacyRenders = rig.transform.root.GetComponentsInChildren<Renderer>()
                .Count(renderer => renderer.enabled && !renderer.forceRenderingOff &&
                    AnimationUtility.CalculateTransformPath(renderer.transform, rig.transform.root)
                        .Contains("/Spark_FlyingRobo_Visual/"));
            log.Add($"{(legacyRenders == 0 ? "PASS" : "FAIL")} Visible renderers on the retired Flying Robo branch: {legacyRenders}.");
            Capture(lab, run, "Full-character", 0);
            var camera = lab.observationCamera;
            var previousTarget = camera.targetTexture;
            var target = new RenderTexture(960, 540, 24);
            target.Create();
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            foreach (bool left in new[] { true, false })
            {
                var arm = rig.GetArm(left);
                string side = left ? "Left" : "Right";
                var original = arm.hand.Find(left ? "Hand.L" : "Hand.R");
                Transform palm = original ? original.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == (left ? "palm_low.001" : "palm_low.002")) : null;
                if (!arm.palmCalibrated || !palm || !arm.indexTip.IsChildOf(palm) || !arm.thumbTip.IsChildOf(palm))
                {
                    log.Add("FAIL " + side + " imported palm frame or finger ancestry.");
                    continue;
                }
                Quaternion localPalm = Quaternion.Inverse(arm.hand.rotation) * palm.rotation;
                Quaternion rest = arm.hand.rotation;
                Vector3 wrist = arm.hand.position;
                Vector3 focus = arm.hand.position + (arm.indexTip.position - arm.hand.position) * .45f;
                Vector3 up = rig.visualRoot.up;
                Vector3 front = rig.face.display.transform.forward;
                Vector3 view = focus + front * .94f + up * .38f + rig.visualRoot.right * (left ? -.24f : .24f);
                lab.View(left ? 1 : 2, true);
                camera.transform.SetPositionAndRotation(view, Quaternion.LookRotation(focus - view, up));
                // Keep the existing laboratory camera on this close-up for both capture and playback.
                var destination = left ? lab.leftView : lab.rightView;
                destination.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                camera.targetTexture = target;
                string sequence = Path.Combine(run, side + "-frames");
                Directory.CreateDirectory(sequence);
                int frames = 0;
                float nextFrame = 0f;
                {
                    foreach (var (label, axis, degrees, pose) in new[]
                    {
                        ("neutral", up, 0f, SparkFinalRig.HandPose.Relaxed),
                        ("outward", up, left ? -70f : 70f, SparkFinalRig.HandPose.Present),
                        ("palm-up", rig.visualRoot.right, 82f, SparkFinalRig.HandPose.Open),
                        ("palm-down", rig.visualRoot.right, -82f, SparkFinalRig.HandPose.Point),
                        ("thumb-opposition", front, left ? -62f : 62f, SparkFinalRig.HandPose.Pinch),
                        ("return", up, 0f, SparkFinalRig.HandPose.Relaxed)
                    })
                    {
                        Quaternion desired = Quaternion.AngleAxis(degrees, axis) * rest;
                        rig.PreviewPose(left, pose);
                        rig.SetManualTarget(left, wrist, desired);
                        float elapsed = 0f, maxPalmDrift = 0f;
                        do
                        {
                            maxPalmDrift = Mathf.Max(maxPalmDrift,
                                Quaternion.Angle(localPalm, Quaternion.Inverse(arm.hand.rotation) * palm.rotation));
                            elapsed += Time.unscaledDeltaTime;
                            RecordFrame();
                            yield return null;
                        } while (elapsed < .95f || elapsed < 2.2f && Quaternion.Angle(arm.hand.rotation, desired) > 2f);
                        float wristGap = Quaternion.Angle(arm.hand.rotation, desired);
                        log.Add($"{(wristGap < 3f && maxPalmDrift < .2f && !arm.clearanceBlocked ? "PASS" : "FAIL")} " +
                            $"{side} {label}. Wrist target delta {wristGap:F2}°, palm local drift {maxPalmDrift:F2}°, chain blocked {arm.clearanceBlocked}.");
                    }
                    rig.ResetManual();
                    float returnBy = Time.unscaledTime + .5f;
                    while (Time.unscaledTime < returnBy) { RecordFrame(); yield return null; }
                }

                rig.PreviewPose(left, SparkFinalRig.HandPose.Open);
                rig.SetManualTarget(left, wrist, rest);
                foreach (var joint in arm.joints) joint.manualSpread = 0f;
                yield return new WaitForSecondsRealtime(.65f);
                var roots = Enumerable.Range(1, 4).Select(digit => arm.joints.First(joint => joint.finger == digit).visual).ToArray();
                Vector3 knuckleCenter = roots.Aggregate(Vector3.zero, (sum, root) => sum + root.position) / roots.Length;
                Vector3 across = (roots[3].position - roots[0].position).normalized;
                Vector3 palmSide = Vector3.Cross(across, knuckleCenter - arm.hand.position).normalized;
                if (Vector3.Dot(palmSide, arm.thumbTip.position - knuckleCenter) < 0f) palmSide = -palmSide;
                int inwardHinges = 0;
                for (int digit = 1; digit <= roots.Length; digit++)
                {
                    var hinges = arm.joints.Where(joint => joint.finger == digit).ToArray();
                    for (int index = 0; index < hinges.Length; index++)
                    {
                        var hinge = hinges[index];
                        var endpoint = index + 1 < hinges.Length ? hinges[index + 1].visual : arm.fingerTips[digit - 1];
                        Vector3 before = endpoint.position;
                        Quaternion prior = hinge.visual.localRotation;
                        hinge.visual.localRotation = hinge.ManualRotation(.1f);
                        if (Vector3.Dot(endpoint.position - before, palmSide) > .0002f) inwardHinges++;
                        hinge.visual.localRotation = prior;
                    }
                }
                log.Add($"{(inwardHinges == 12 ? "PASS" : "FAIL")} {side} {inwardHinges}/12 original finger hinges curl toward the palm.");

                if (!left)
                {
                    Vector3 along = (knuckleCenter - arm.hand.position).normalized;
                    Vector3 aim = knuckleCenter + along * .025f;
                    Vector3 handView = aim + palmSide * .87f + across * .27f - along * .15f;
                    destination.SetPositionAndRotation(handView, Quaternion.LookRotation(aim - handView, along));
                    lab.View(2, true);
                    var foreground = new Component[] { lab.rightContact, lab.leftContact, lab.isolatedLever }
                        .Where(fixture => fixture)
                        .SelectMany(fixture => fixture.GetComponentsInChildren<Renderer>(true))
                        .Where(renderer => !renderer.forceRenderingOff).Distinct().ToArray();
                    foreach (var renderer in foreground) renderer.forceRenderingOff = true;
                    Vector3[] openTips = arm.fingerTips.Select(tip => Quaternion.Inverse(arm.hand.rotation) * (tip.position - arm.hand.position)).ToArray();
                    Vector3 localPalmSide = Quaternion.Inverse(arm.hand.rotation) * palmSide;
                    Capture(lab, run, "Right-fingers-open", -1);
                    for (int digit = 1; digit <= roots.Length; digit++)
                    {
                        foreach (var joint in arm.joints) joint.manualCurl = joint.finger == digit ? .42f : 0f;
                        float end = Time.unscaledTime + .7f;
                        while (Time.unscaledTime < end) { RecordFrame(); yield return null; }
                        var tip = arm.fingerTips[digit - 1];
                        Vector3 position = Quaternion.Inverse(arm.hand.rotation) * (tip.position - arm.hand.position);
                        float towardPalm = Vector3.Dot(position - openTips[digit - 1], localPalmSide);
                        log.Add($"{(towardPalm > .005f ? "PASS" : "FAIL")} Right finger {digit} individual curl {towardPalm:F3} m inward.");
                        Capture(lab, run, "Right-finger-" + digit, -1);
                    }
                    float openAperture = arm.aperture;
                    rig.PreviewPose(false, SparkFinalRig.HandPose.Pinch);
                    float pinchEnd = Time.unscaledTime + .75f;
                    while (Time.unscaledTime < pinchEnd) { RecordFrame(); yield return null; }
                    log.Add($"{(arm.aperture < openAperture - .005f ? "PASS" : "FAIL")} Right pinch closes from {openAperture:F3} to {arm.aperture:F3} m.");
                    Capture(lab, run, "Right-fingers-pinch", -1);
                    rig.PreviewPose(false, SparkFinalRig.HandPose.Open);
                    foreach (var joint in arm.joints) joint.manualSpread = 0f;
                    float releaseEnd = Time.unscaledTime + .85f;
                    while (Time.unscaledTime < releaseEnd) { RecordFrame(); yield return null; }
                    float releaseError = arm.fingerTips.Select((tip, index) => Vector3.Distance(openTips[index],
                        Quaternion.Inverse(arm.hand.rotation) * (tip.position - arm.hand.position))).Max();
                    log.Add($"{(releaseError < .003f ? "PASS" : "FAIL")} Right fingers release to open pose within {releaseError:F4} m.");
                    foreach (var renderer in foreground) renderer.forceRenderingOff = false;
                }
                rig.ResetManual();
                log.Add($"{side} palm sequence: {frames} real Unity frames sampled at up to 15 Hz.");
                camera.targetTexture = previousTarget;

                void RecordFrame()
                {
                    if (Time.unscaledTime < nextFrame) return;
                    nextFrame = Time.unscaledTime + 1f / 15f;
                    RenderTexture prior = RenderTexture.active;
                    try
                    {
                        camera.Render();
                        RenderTexture.active = target;
                        pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        pixels.Apply(false, false);
                        File.WriteAllBytes(Path.Combine(sequence, $"{++frames:D4}.jpg"), pixels.EncodeToJPG(91));
                    }
                    finally { RenderTexture.active = prior; }
                }
            }
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(pixels);
            lab.View(3, true);
            yield return new WaitForSecondsRealtime(.45f);
            Capture(lab, run, "Visor-front", 3);
            for (int i = 0; i < 4; i++)
            {
                float angle = i switch { 0 => -32f, 1 => 32f, 2 => -62f, _ => 62f };
                Vector3 aim = rig.face.display.bounds.center;
                Vector3 view = aim + Quaternion.AngleAxis(angle, rig.visualRoot.up) * (lab.faceView.position - aim);
                camera.transform.SetPositionAndRotation(view, Quaternion.LookRotation(aim - view, rig.visualRoot.up));
                Capture(lab, run, "Visor-angle-" + angle, -1);
            }
            File.WriteAllLines(Path.Combine(run, "Verification.txt"), log);
            File.WriteAllText(Path.Combine(Folder, "Latest_Palms.txt"), run);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator VerifyVisor(SparkFinalAnimationLab lab)
        {
            string run = Folder + "/Visor_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            var report = new List<string> { $"Final visor on the original curved display · Unity {Application.unityVersion} · {SystemInfo.graphicsDeviceType}" };
            void Record(bool passed, string message)
            {
                report.Add((passed ? "PASS " : "FAIL ") + message);
                File.WriteAllLines(run + "/Verification.txt", report);
            }
            var rig = lab.rig;
            var face = rig.face;
            var character = rig.character;
            lab.View(3, true);
            character.SetState(SparkState.Idle);
            yield return new WaitForSecondsRealtime(.65f);
            var surface = face.display.GetComponent<MeshFilter>().sharedMesh;
            var shell = rig.body.GetComponentsInChildren<MeshRenderer>(true).Single(renderer => renderer.name == "Circle");
            float projectedWidth = surface.bounds.size.x * face.display.transform.lossyScale.x / shell.bounds.size.y;
            float projectedHeight = surface.bounds.size.y * face.display.transform.lossyScale.y / shell.bounds.size.y;
            Record(surface.vertexCount == 825 && projectedWidth is > .63f and < .66f && projectedHeight is > .37f and < .40f,
                $"Active display uses {surface.vertexCount} shell samples, with a projected width/height of {projectedWidth:F3}/{projectedHeight:F3} shell diameters. " +
                $"Mesh: {AssetDatabase.GetAssetPath(surface)}.");
            var properties = new MaterialPropertyBlock();
            face.display.GetPropertyBlock(properties);
            var output = properties.GetTexture("_FaceTex") as Texture2D;
            var idlePixels = output ? output.GetPixels32() : Array.Empty<Color32>();
            RectInt Glyph(Color32[] pixels, int x0, int y0, int x1, int y1)
            {
                if (pixels.Length != SparkFinalFace.W * SparkFinalFace.H) return default;
                Vector2Int min = new Vector2Int(x1, y1), max = new Vector2Int(x0 - 1, y0 - 1);
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        if (pixels[y * SparkFinalFace.W + x].a <= 127) continue;
                        min = Vector2Int.Min(min, new Vector2Int(x, y));
                        max = Vector2Int.Max(max, new Vector2Int(x, y));
                    }
                return max.x < min.x ? default : new RectInt(min.x, min.y, max.x - min.x + 1, max.y - min.y + 1);
            }
            RectInt leftEye = Glyph(idlePixels, 22, 29, 70, 64), rightEye = Glyph(idlePixels, 90, 29, 138, 64);
            RectInt leftBrow = Glyph(idlePixels, 20, 64, 71, 85), rightBrow = Glyph(idlePixels, 89, 64, 140, 85);
            RectInt smile = Glyph(idlePixels, 56, 9, 104, 29);
            Record(face.RenderedState == SparkState.Idle && leftEye.height >= 29 && rightEye.height >= 29 &&
                leftEye.width <= 28 && rightEye.width <= 28 && leftBrow.width >= 33 && rightBrow.width >= 33 &&
                leftBrow.yMin >= leftEye.yMax + 2 && rightBrow.yMin >= rightEye.yMax + 2 &&
                smile.width >= 38 && smile.height >= 11 && smile.yMax < leftEye.yMin,
                $"Idle texture: eyes {leftEye.width}×{leftEye.height}/{rightEye.width}×{rightEye.height}, " +
                $"independent brows {leftBrow.width}/{rightBrow.width}, lower smile {smile.width}×{smile.height}.");
            Capture(lab, run, "01-idle-front", 3);
            var aim = face.display.bounds.center;
            var view = aim + Quaternion.AngleAxis(33f, rig.visualRoot.up) * (lab.faceView.position - aim);
            lab.observationCamera.transform.SetPositionAndRotation(view, Quaternion.LookRotation(aim - view, rig.visualRoot.up));
            Capture(lab, run, "02-idle-three-quarter", -1);
            view = aim + Quaternion.AngleAxis(-33f, rig.visualRoot.up) * (lab.faceView.position - aim);
            lab.observationCamera.transform.SetPositionAndRotation(view, Quaternion.LookRotation(aim - view, rig.visualRoot.up));
            Capture(lab, run, "02-idle-opposite-three-quarter", -1);
            Capture(lab, run, "02-idle-gameplay-scale", 0);

            float blinkEnd = Time.unscaledTime + 5.8f;
            bool blinkRendered = false;
            while (output && Time.unscaledTime < blinkEnd && !blinkRendered)
            {
                yield return null;
                if (character.VisualEyeOpening > .65f) continue;
                var closed = output.GetPixels32();
                blinkRendered = Glyph(closed, 22, 29, 70, 64).height is > 0 and < 23 &&
                    Glyph(closed, 90, 29, 138, 64).height is > 0 and < 23 &&
                    Glyph(closed, 20, 64, 71, 85).width >= 33 && Glyph(closed, 89, 64, 140, 85).width >= 33;
            }
            Record(blinkRendered, "The native blink lowers both eyelids while the brows stay in place.");
            if (blinkRendered) Capture(lab, run, "02-native-blink", 3);

            foreach (var (state, activity, screenshot) in new[] {
                (SparkState.Listening, SparkFinalFace.Activity.Listening, "03-listening"),
                (SparkState.Thinking, SparkFinalFace.Activity.Thinking, "04-thinking"),
                (SparkState.Teaching, SparkFinalFace.Activity.Teaching, "05-teaching"),
            })
            {
                character.SetState(state);
                yield return new WaitForSecondsRealtime(.25f);
                Record(face.RenderedState == state && face.RenderedActivity == activity,
                    $"Live character state drives the {activity} expression.");
                Capture(lab, run, screenshot, 3);
            }
            var voice = character.Voice;
            if (voice && !voice.isPlaying)
            {
                var prior = voice.clip;
                var clip = AudioClip.Create("Isolated visor playback clock", 48000, 1, 24000, false);
                voice.clip = clip;
                voice.Play();
                character.SetViseme(SparkMouth.Oo);
                yield return new WaitForSecondsRealtime(.3f);
                Record(face.RenderedState == SparkState.Speaking && face.RenderedPlayback && face.RenderedMouthOpening > .045f,
                    $"The existing AudioSource and original viseme drive the talking mouth. Opening {face.RenderedMouthOpening:F3}.");
                Capture(lab, run, "06-speaking", 3);
                character.SetWarning(true);
                yield return new WaitForSecondsRealtime(.25f);
                Record(face.RenderedState == SparkState.Warning && face.RenderedActivity == SparkFinalFace.Activity.Warning &&
                    !face.RenderedPlayback, "Current warning overrides speech visuals.");
                Capture(lab, run, "07-warning", 3);
                character.Interrupt();
                character.SetWarning(false);
                character.SetState(SparkState.Idle);
                yield return new WaitForSecondsRealtime(.4f);
                Record(!voice.isPlaying && face.RenderedState == SparkState.Idle && face.RenderedMouthOpening < .025f,
                    "Native interruption stops playback and restores the calm idle face.");
                voice.Stop();
                voice.clip = prior;
                UnityEngine.Object.Destroy(clip);
            }
            else Record(false, "The original audio source was unavailable for the native interruption test.");
            Capture(lab, run, "08-restored-idle", 3);
            bool lever = lab.TestLever();
            double leverDeadline = EditorApplication.timeSinceStartup + 22;
            while (lab.LeverRunning && EditorApplication.timeSinceStartup < leverDeadline) yield return null;
            Record(lever && lab.LeverVerified, lab.Status);
            File.WriteAllText(Folder + "/Latest_Visor.txt", run);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator VerifyAdvanced(SparkFinalAnimationLab lab)
        {
            string run = Folder + "/Advanced_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            var report = new List<string> { "Targeted original left arm and simultaneous contact · isolated Unity Play Mode" };
            void Record(bool passed, string message)
            {
                report.Add((passed ? "PASS " : "FAIL ") + message);
                File.WriteAllLines(run + "/Verification.txt", report);
            }
            var rig = lab.rig;
            var arm = rig.left;
            yield return new WaitForSecondsRealtime(.7f);
            int restLinks = arm.activeLinks;
            Vector3 shoulder = rig.VisibleShoulder(arm);
            var outward = Vector3.ProjectOnPlane(shoulder - rig.body.position, rig.visualRoot.up).normalized;
            float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
            Vector3 goal = shoulder + (outward + rig.visualRoot.up * .18f).normalized * ((arm.links.Length - .33f) * pitch);
            rig.SetManualTarget(true, goal, arm.hand.rotation);
            rig.PreviewPose(true, SparkFinalRig.HandPose.Open);
            double limit = EditorApplication.timeSinceStartup + 15;
            while (Vector3.Distance(arm.hand.position, goal) > .015f && EditorApplication.timeSinceStartup < limit)
                yield return null;
            float gap = Vector3.Distance(arm.hand.position, goal);
            float length = Vector3.Distance(shoulder, arm.hand.position);
            bool fixedSize = arm.links.Select((link, i) => (link.GetChild(0).localScale - arm.linkRestScales[i]).sqrMagnitude)
                .All(error => error < .00000001f);
            Record(gap <= .015f && !arm.clearanceBlocked && !arm.capacityExceeded && arm.activeLinks == arm.links.Length && fixedSize,
                $"Original left arm near maximum {arm.activeLinks}/{arm.links.Length}, {length:F3} m, wrist error {gap:F4} m. " +
                $"Fixed scale {fixedSize}; obstruction {arm.clearanceBlocked}.");
            var camera = lab.observationCamera;
            Vector3 target = (shoulder + arm.hand.position) * .5f;
            var view = target + rig.face.display.transform.forward * length * .90f + rig.visualRoot.up * length * .15f;
            camera.transform.SetPositionAndRotation(view, Quaternion.LookRotation(target - view, rig.visualRoot.up));
            camera.fieldOfView = 52f;
            Capture(lab, run, "01-left-maximum", -1);
            rig.ResetManual();
            limit = EditorApplication.timeSinceStartup + 15;
            do { yield return null; }
            while (arm.returningToDriver && EditorApplication.timeSinceStartup < limit);
            Record(!arm.returningToDriver && !arm.clearanceBlocked && Vector3.Distance(arm.hand.position, arm.wristDriver.position) <= .01f,
                $"Original left arm retracted to its native driver. Links {arm.activeLinks}, initial {restLinks}; sampled wrist step {arm.peakEndpointJump:F4} m.");
            lab.View(0, true);

            var left = lab.leftContact;
            var right = lab.rightContact;
            var leftInitial = left.item.position;
            var rightInitial = right.item.position;
            bool acquired = lab.StartDualContact();
            limit = EditorApplication.timeSinceStartup + 30;
            bool simultaneous = false;
            while ((left.Running || right.Running) && EditorApplication.timeSinceStartup < limit)
            {
                if (!simultaneous && left.IsHolding && right.IsHolding && left.Contact.valid && right.Contact.valid)
                {
                    simultaneous = true;
                    Capture(lab, run, "02-two-original-hands-in-custody", 0);
                }
                yield return null;
            }
            Record(acquired && simultaneous && left.State == SparkFinalContactFixture.Phase.Complete &&
                right.State == SparkFinalContactFixture.Phase.Complete,
                $"Independent simultaneous prop transfer. Both held at once {simultaneous}; left {left.State} ({left.Result}), right {right.State} ({right.Result}).");
            lab.Stop();
            left.item.position = leftInitial;
            right.item.position = rightInitial;
            Physics.SyncTransforms();
            yield return new WaitForSecondsRealtime(1);
            acquired = lab.StartDualContact();
            limit = EditorApplication.timeSinceStartup + 20;
            while (left.Running && right.Running && !(left.IsHolding && right.IsHolding) && EditorApplication.timeSinceStartup < limit)
                yield return null;
            bool inCustody = left.IsHolding && right.IsHolding;
            var leftAtCancel = left.item.position;
            var rightAtCancel = right.item.position;
            lab.Stop();
            yield return new WaitForSecondsRealtime(1.2f);
            Record(acquired && inCustody && !left.Running && !right.Running && !rig.manualPreview &&
                Vector3.Distance(left.item.position, leftAtCancel) <= .001f &&
                Vector3.Distance(right.item.position, rightAtCancel) <= .001f,
                $"Cancellation during dual custody released both arms. Simultaneous custody at stop {inCustody}; props stayed in place.");
            Capture(lab, run, "03-cancelled", 0);
            var voice = rig.character.Voice;
            if (voice && !voice.isPlaying)
            {
                var previousClip = voice.clip;
                var silence = AudioClip.Create("Editor interrupt fixture", 32000, 1, 16000, false);
                voice.clip = silence;
                voice.Play();
                rig.character.SetViseme(SparkMouth.Ah);
                yield return new WaitForSecondsRealtime(.24f);
                bool started = rig.face.RenderedPlayback && voice.isPlaying;
                rig.character.Interrupt();
                yield return new WaitForSecondsRealtime(.42f);
                Record(started && !voice.isPlaying && !rig.face.RenderedPlayback &&
                    rig.face.RenderedMouthOpening <= .04f, "Existing speech interruption stopped playback and returned the visor mouth to silence.");
                voice.Stop();
                voice.clip = previousClip;
                UnityEngine.Object.Destroy(silence);
            }
            else Record(false, "An idle original speech source was unavailable for the interruption fixture.");
            File.WriteAllText(Folder + "/Latest_Advanced.txt", run);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Verify(SparkFinalAnimationLab lab)
        {
            string run = Folder + "/" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            var lines = new List<string> { "Spark final character · isolated Unity Editor Play Mode",
                $"Unity {Application.unityVersion} · {SystemInfo.graphicsDeviceType}" };
            void Report(bool ok, string message)
            {
                lines.Add((ok ? "PASS " : "FAIL ") + message);
                File.WriteAllLines(run + "/Verification.txt", lines);
            }
            var rig = lab.rig;
            yield return new WaitForSecondsRealtime(.8f);
            Report(SparkFinalValidation.Check(rig, false), "Original FBX hand mapping and sampled chain state.");
            Capture(lab, run, "01-full-character", 0);
            foreach (bool left in new[] { true, false })
            {
                var arm = rig.GetArm(left);
                int view = left ? 1 : 2;
                string side = left ? "left" : "right";
                Vector3 shoulder = arm.shoulder.position;
                Vector3 rest = arm.hand.position;
                Vector3 direction = (rest - shoulder).normalized;
                var wrist = arm.hand.rotation;
                int linksAtRest = arm.activeLinks;
                float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                Vector3 target = rest + direction * pitch * 3;
                rig.SetManualTarget(left, target, Quaternion.AngleAxis(25, direction) * wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Pinch);
                yield return new WaitForSecondsRealtime(2f);
                float distance = Vector3.Distance(arm.hand.position, target);
                float linkError = 0;
                for (int i = 0; i < arm.activeLinks; i++)
                    linkError = Mathf.Max(linkError, Mathf.Abs(Vector3.Distance(arm.solver.Best[i], arm.solver.Best[i + 1]) - pitch));
                int movingJoints = arm.joints.Count(j => Quaternion.Angle(j.rest, j.visual.localRotation) > 4f);
                Report(!arm.clearanceBlocked && !arm.capacityExceeded && distance <= .01f && linkError <= .0001f &&
                    arm.activeLinks > linksAtRest && movingJoints >= 12,
                    $"{side} three-pitch extension, link length, wrist target and pinch. Error {distance:F4} m, link error {linkError:F6} m, " +
                    $"links {linksAtRest} → {arm.activeLinks}, rotatable joints {movingJoints}/15, obstacle={arm.clearanceBlocked}, bend={arm.bendDegrees:F1}°.");
                Capture(lab, run, "02-" + side + "-pinch", view);
                rig.SetManualTarget(left, rest, wrist);
                rig.PreviewPose(left, SparkFinalRig.HandPose.Relaxed);
                yield return new WaitForSecondsRealtime(1.8f);
                Report(Vector3.Distance(arm.hand.position, rest) <= .01f && !arm.clearanceBlocked,
                    side + " retraction to the captured resting pose.");
                rig.ResetManual();
                yield return null;
            }
            rig.PreviewPose(true, SparkFinalRig.HandPose.Open);
            rig.PreviewPose(false, SparkFinalRig.HandPose.Open);
            yield return new WaitForSecondsRealtime(.65f);
            Report(rig.left.manual && rig.right.manual && !rig.left.clearanceBlocked && !rig.right.clearanceBlocked &&
                rig.left.joints.Any(j => j.spreadLimit > 0f && Mathf.Abs(j.manualSpread) > .01f) &&
                rig.right.joints.Any(j => j.spreadLimit > 0f && Mathf.Abs(j.manualSpread) > .01f),
                "Independent dual-hand controls articulate spread on both original hands.");
            rig.ResetManual();
            yield return null;
            var longArm = rig.right;
            var origin = rig.VisibleShoulder(longArm);
            var sideDirection = Vector3.ProjectOnPlane(origin - rig.body.position, rig.visualRoot.up).normalized;
            float maxPitch = longArm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
            var farTarget = origin + (sideDirection + rig.visualRoot.up * .16f).normalized *
                ((longArm.links.Length - .33f) * maxPitch);
            rig.SetManualTarget(false, farTarget, longArm.hand.rotation);
            rig.PreviewPose(false, SparkFinalRig.HandPose.Open);
            double reachDeadline = EditorApplication.timeSinceStartup + 14;
            while (Vector3.Distance(longArm.hand.position, farTarget) > .015f &&
                EditorApplication.timeSinceStartup < reachDeadline) yield return null;
            Report(longArm.activeLinks == longArm.links.Length && !longArm.clearanceBlocked && !longArm.capacityExceeded &&
                Vector3.Distance(longArm.hand.position, farTarget) <= .015f &&
                longArm.links.Select((link, index) => (link.GetChild(0).localScale - longArm.linkRestScales[index]).sqrMagnitude)
                    .All(error => error < .00000001f),
                $"Near-maximum right reach. Active {longArm.activeLinks}/{longArm.links.Length}, distance {Vector3.Distance(origin,longArm.hand.position):F3} m, " +
                $"target error {Vector3.Distance(longArm.hand.position,farTarget):F4} m, obstacle={longArm.clearanceBlocked}, fixed original mesh scales.");
            Vector3 midpoint = (origin + longArm.hand.position) * .5f;
            float span = Vector3.Distance(origin, longArm.hand.position);
            var lens = lab.observationCamera;
            Vector3 capturePosition = midpoint + rig.face.display.transform.forward * span * .85f + rig.visualRoot.up * span * .18f;
            lens.transform.SetPositionAndRotation(capturePosition, Quaternion.LookRotation(midpoint - capturePosition, rig.visualRoot.up));
            lens.fieldOfView = 52f;
            Capture(lab, run, "07-maximum-extension", -1);
            lab.View(0, true);
            rig.ResetManual();
            double returnDeadline = EditorApplication.timeSinceStartup + 14;
            do { yield return null; }
            while (longArm.returningToDriver && EditorApplication.timeSinceStartup < returnDeadline);
            Report(!longArm.returningToDriver && !longArm.clearanceBlocked &&
                Vector3.Distance(longArm.hand.position, longArm.wristDriver.position) < .01f,
                $"Near-maximum release returns to the original wrist driver. Active links {longArm.activeLinks}, " +
                $"peak sampled wrist step {longArm.peakEndpointJump:F4} m.");

            var blockedTarget = longArm.hand.position + (longArm.hand.position - longArm.shoulder.position).normalized * maxPitch * 2.5f;
            var obstacle = new GameObject("Isolated withdrawal obstruction");
            obstacle.transform.position = blockedTarget;
            var obstruction = obstacle.AddComponent<SphereCollider>();
            obstruction.radius = maxPitch * .42f;
            Physics.SyncTransforms();
            rig.SetManualTarget(false, blockedTarget, longArm.hand.rotation);
            yield return new WaitForSecondsRealtime(1.5f);
            float clearance = Vector3.Distance(longArm.hand.position, blockedTarget) - obstruction.radius;
            Report(clearance >= 0f && longArm.clearanceBlocked,
                $"Original hand rejects a real collider-blocked wrist target with {clearance:F4} m of center-to-surface clearance.");
            UnityEngine.Object.Destroy(obstacle);
            rig.ResetManual();
            yield return new WaitForSecondsRealtime(1.0f);
            Report(!longArm.clearanceBlocked && !longArm.returningToDriver,
                "Original arm returns to automatic pose after the isolated obstruction test.");

            var face = rig.face;
            rig.character.SetState(SparkState.Listening);
            yield return new WaitForSecondsRealtime(.17f);
            Report(face.RenderedState == SparkState.Listening, "Digital face consumes the live character state.");
            rig.character.SetWarning(true);
            yield return new WaitForSecondsRealtime(.17f);
            Report(face.RenderedState == SparkState.Warning && !face.RenderedPlayback, "Authoritative warning takes precedence.");
            rig.character.SetWarning(false);
            rig.character.SetState(SparkState.Idle);
            var speaker = rig.character.Voice;
            if (speaker && !speaker.isPlaying)
            {
                var clip = AudioClip.Create("Isolated playback clock", 24000, 1, 24000, false);
                var originalClip = speaker.clip;
                speaker.clip = clip;
                speaker.Play();
                rig.character.SetViseme(SparkMouth.Ah);
                yield return new WaitForSecondsRealtime(.22f);
                Report(face.RenderedPlayback && face.RenderedState == SparkState.Speaking && face.RenderedMouthOpening > .05f,
                    $"Existing audio playback and native viseme animate the actual face, opening {face.RenderedMouthOpening:F3}.");
                Capture(lab, run, "04-live-playback", 3);
                speaker.Stop();
                speaker.clip = originalClip;
                rig.character.ClearViseme();
                UnityEngine.Object.Destroy(clip);
            }
            else Report(false, "No idle native AudioSource was available for speech synchronization.");
            bool started = lab.Play();
            Report(started, "Repeatable showcase acquires the idle isolated rig.");
            yield return new WaitForSecondsRealtime(1.4f);
            lab.SetPaused(true);
            string stage = lab.Status;
            yield return new WaitForSecondsRealtime(.5f);
            Report(lab.Paused && lab.Running && lab.Status == stage, "Showcase pauses and retains its current stage.");
            lab.SetPaused(false);
            double deadline = EditorApplication.timeSinceStartup + 115;
            bool faceCaptured = false, handlingCaptured = false, switchCaptured = false;
            string switchEvidence = "";
            var tick = Stopwatch.StartNew();
            int frames = 0;
            while (lab.Running && EditorApplication.timeSinceStartup < deadline)
            {
                frames++;
                if (!faceCaptured && rig.face.preview && rig.face.previewState == SparkState.Speaking)
                {
                    Capture(lab, run, "04-face-viseme", 3);
                    faceCaptured = true;
                }
                if (!handlingCaptured && (lab.leftContact.State == SparkFinalContactFixture.Phase.Carry ||
                    lab.rightContact.State == SparkFinalContactFixture.Phase.Carry))
                {
                    Capture(lab, run, "03-physical-contact", lab.leftContact.Running ? 1 : 2);
                    handlingCaptured = true;
                }
                if (!switchCaptured && lab.LeverVerified)
                {
                    switchEvidence = lab.Status;
                    Capture(lab, run, "06-native-switch", 2);
                    switchCaptured = true;
                }
                yield return null;
            }
            Report(started && lab.ShowcaseCompleted && faceCaptured, "Showcase resumes, reaches speech preview and returns to idle.");
            Report(switchCaptured, switchCaptured ? switchEvidence : "Showcase did not verify the original native switch and fingertip contact.");
            foreach (var fixture in new[] { lab.leftContact, lab.rightContact })
                Report(fixture.State == SparkFinalContactFixture.Phase.Complete,
                    $"{(fixture.left ? "Left" : "Right")} contact, lift, travel, rotation and placement. {fixture.Result}. " +
                    $"Thumb/index gaps {fixture.Contact.thumbGap:F4}/{fixture.Contact.indexGap:F4} m, opposing={fixture.Contact.opposed}. " +
                    $"Penetration {fixture.Contact.thumbPenetration:F4}/{fixture.Contact.indexPenetration:F4} m.");
            lab.Stop();
            Report(lab.Play(), "Showcase can be started again.");
            yield return new WaitForSecondsRealtime(1.5f);
            lab.Stop();
            Report(!lab.Running && !lab.Paused && !rig.manualPreview && !rig.face.preview &&
                !lab.leftContact.Running && !lab.rightContact.Running, "Cancellation releases isolated visual control and restores automatic pose.");
            Capture(lab, run, "05-recovered", 0);
            lines.Add($"Editor sample {frames} frames over {tick.Elapsed.TotalSeconds:F1} seconds including live capture. Device timing requires Android.");
            lines.Add("Scope: isolated animation and collider-backed props. Native circuit mutations, real voice capture and Android performance are separate.");
            string result = string.Join("\n", lines);
            File.WriteAllText(run + "/Verification.txt", result);
            File.WriteAllText(Folder + "/Latest.txt", run + "\n" + result);
            EditorApplication.ExitPlaymode();
        }

        private static void Capture(SparkFinalAnimationLab lab, string folder, string name, int view)
        {
            var camera = lab.observationCamera;
            if (!camera) return;
            var previous = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                if (view >= 0) lab.View(view, true);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(folder + "/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(image);
            }
        }
    }
}
#endif
