#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ProjectSpark.FlyingRoboReplacement;
using ProjectSpark.Gameplay;
using ProjectSpark.VisualV4;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkRobotVisualRepairVerification
    {
        internal const string Folder = "Reports/Spark_Robot_AAA_Repair";

        internal static async Task Verify(Action<string> log, string set, bool exercise, bool cinematic = false)
        {
            var executive = Object.FindObjectsByType<SparkProExecutive>(FindObjectsSortMode.None).Single();
            var rig = executive.GetComponentsInChildren<SparkRobotVisualRig>(true).Single();
            var skin = rig.GetComponents<SparkAaaV4ArmSkin>().Single();
            var arms = executive.GetComponents<SparkTelescopicArms>().Single();
            var character = executive.GetComponent<SparkProCharacter>();
            executive.SetSpeakAnswers(false);
            await Wait(() => arms.BindRig() && rig.gameObject.activeInHierarchy && (!exercise || rig.FollowsNativeHands), 6);
            if (cinematic) await Task.Delay(420);
            var bridge = executive.GetComponent<SparkRobotReplacementBridge>();
            log($"BINDING | root={executive.name} | active={rig.gameObject.activeInHierarchy} | visual enabled={rig.enabled} | native controller bound={arms.IsBound} | visible hand following={rig.FollowsNativeHands} | bridge enabled={bridge.isActiveAndEnabled} | bridge ready={bridge.ReadyForVisualReplacement} | wrist left={character.ResolveOriginalAnchor("Wrist_L")} | wrist right={character.ResolveOriginalAnchor("Wrist_R")} | {arms.LastError}");
            var manager = Object.FindFirstObjectByType<LevelGamePlayManager>();
            if (manager && manager.LevelProgression) manager.LevelProgression.enabled = false;
            foreach (var reward in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) reward.enabled = false;
            string checkpointKey = null;
            if (manager && manager.LevelProgression)
            {
                using var progression = new SerializedObject(manager.LevelProgression);
                checkpointKey = progression.FindProperty("saveKey").stringValue;
            }
            string SaveState() => !string.IsNullOrEmpty(checkpointKey) && PlayerPrefs.HasKey(checkpointKey) ? PlayerPrefs.GetString(checkpointKey) : null;
            string original = SaveState();
            using var rigState = new SerializedObject(rig);
            var visor = (Renderer)rigState.FindProperty("visor").objectReferenceValue;
            var shell = rig.transform.Find("Spark_V4_ReferenceShell");
            var meshes = rig.GetComponentsInChildren<MeshFilter>(true);
            var v5 = meshes.Where(f => f.sharedMesh && f.sharedMesh.name.StartsWith("SparkV5_", StringComparison.Ordinal)).ToArray();
            var v6 = meshes.Where(f => f.sharedMesh && f.sharedMesh.name.StartsWith("SparkV6_", StringComparison.Ordinal)).ToArray();
            log($"Live original rig | visual record complete={rig.HasCompleteModel} | followers={rig.FollowsNativeHands} | legacy hidden={bridge.LegacyPresentationHidden} | collisions={arms.HasNativeCollisionConfiguration} | native arm controller count=1 | V4 skin={skin.enabled} | V5 replacements={v5.Length}/64");
            log($"Mesh audit | visible missing={meshes.Count(f => !f.sharedMesh && f.TryGetComponent<Renderer>(out var renderer) && renderer.enabled)} | V5 unreadable at runtime={v5.Count(f => !f.sharedMesh.isReadable)} | distinct V5 mesh references={v5.Select(f => f.sharedMesh).Distinct().Count()}");
            foreach (string name in new[] { "L_Shoulder_Hub_Outer", "R_Shoulder_Hub_Outer", "L_Hand_Palm_Core", "R_Hand_Palm_Core", "L_Wrist_Cuff", "R_Wrist_Cuff" })
            {
                var filter = meshes.Single(f => f.name == name);
                var material = filter.GetComponent<Renderer>().sharedMaterial;
                log($"PART {name} | mesh={filter.sharedMesh.name} | verts={filter.sharedMesh.vertexCount} | size={filter.sharedMesh.bounds.size:F4} | shader={material.shader.name} | material={material.name}");
            }
            var up = shell.up;
            var forward = (visor.bounds.center - shell.position).normalized;
            var right = Vector3.Cross(up, forward).normalized;
            string folder = cinematic ? ProjectSpark.VisualV5.Editor.SparkHandRefinementV5Editor.CinematicReport : Folder;
            using var shots = new Shots(rig, folder, set, up, forward, right);
            using var gameplay = cinematic ? new Shots(rig, folder, "Gameplay", up, forward, right, studio: false) : null;
            if (cinematic)
            {
                var sleeves = meshes.Where(m => m.name is "V4_Left_ArmSkin" or "V4_Right_ArmSkin").ToArray();
                log($"V6 | baked geometry={v6.Length} | unique={v6.Select(m => m.sharedMesh).Distinct().Count()} | arm surfaces={sleeves.Length} | visible colliders={rig.GetComponentsInChildren<Collider>(true).Length} | LOD roots={character.OriginalModelRoots.Count(t => t)}");
                if (v6.Length != 80 || sleeves.Length != 2 || sleeves.Any(m => !m.sharedMesh || m.sharedMesh.subMeshCount != 4) ||
                    !arms.HasNativeCollisionConfiguration || character.OriginalModelRoots.Count(t => t) != 4 || rig.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("V6 geometry, original LODs, or collision ownership failed validation.");
                gameplay.Full("Relaxed", forward + right * .28f + up * .09f);
                shots.Full("Relaxed", forward + right * .38f + up * .13f);
                foreach (var (label, handSide, cameraSide) in new[] { ("Left_Hand", rig.LeftVisualHand, -right), ("Right_Hand", rig.RightVisualHand, right) })
                {
                    Bounds bounds = HandBounds(handSide);
                    Vector3 view = handSide.forward + cameraSide * .19f + up * .12f;
                    shots.Detail(label, bounds.center, view, bounds.extents.magnitude * 1.42f);
                    gameplay.Detail(label, bounds.center, view, bounds.extents.magnitude * 1.42f);
                }
            }
            shots.Full("Front", forward);
            shots.Full("Rear", -forward);
            shots.Full("Left", -right);
            shots.Full("Right", right);
            shots.Full("Three_Quarter", forward + .62f * right + .19f * up);
            var shoulder = meshes.Single(filter => filter.name == "L_Shoulder_Hub_Outer").GetComponent<Renderer>().bounds;
            shots.Detail("Shoulder", shoulder.center, forward - right * .8f + up * .25f, shoulder.extents.magnitude * 2.4f);
            var hand = HandBounds(rig.RightVisualHand);
            shots.Detail("Hand", hand.center, forward + right * .5f, hand.extents.magnitude * 1.55f);
            if (!exercise || !arms.IsBound || !rig.FollowsNativeHands) return;

            character.SetState(SparkState.Speaking);
            character.SetViseme(SparkMouth.Ah);
            await Wait(() => rig.VisorVoiceLevel > .02f, 3);
            shots.Detail("Speaking", visor.bounds.center, forward + .15f * right, visor.bounds.size.magnitude * .82f);
            gameplay?.Detail("Speaking", visor.bounds.center, forward + .15f * right, visor.bounds.size.magnitude * .82f);
            log($"SPEAKING | state={character.State} | visor voice opening={rig.VisorVoiceLevel:F3} | native viseme sample");
            character.ClearViseme();
            character.SetState(SparkState.Idle);

            if (manager && manager.LayoutLoader && manager.LayoutLoader.ActiveLayout) manager.LayoutLoader.UnloadLevel();
            Physics.SyncTransforms();
            var nativeLeft = character.GetAnchor("Shoulder_L");
            var nativeRight = character.GetAnchor("Shoulder_R");
            var leftWrist = character.ResolveOriginalAnchor("Wrist_L");
            var rightWrist = character.ResolveOriginalAnchor("Wrist_R");
            var restingLeft = leftWrist.rotation;
            var restingRight = rightWrist.rotation;
            bool startedLeft = Reach(Side.Left, nativeLeft, -right, out var goalLeft);
            bool startedRight = Reach(Side.Right, nativeRight, right, out var goalRight);
            log($"EXTENSION | configured max={arms.MaximumReach:F3} m | left request={startedLeft}, span={Vector3.Distance(nativeLeft.position, goalLeft):F3} | right request={startedRight}, span={Vector3.Distance(nativeRight.position, goalRight):F3}");
            bool reached = await Wait(() => (!startedLeft || arms.LeftContactConfirmed) && (!startedRight || arms.RightContactConfirmed), 11);
            log($"EXTENDED | settled={reached} | right gap={arms.RightGripError:F4} m | left gap={arms.LeftGripError:F4} m | {arms.Status}");
            log($"WRISTS | left rotation change={Quaternion.Angle(restingLeft, leftWrist.rotation):F1} deg, visual error={Quaternion.Angle(leftWrist.rotation, rig.LeftVisualHand.rotation):F2} deg | right rotation change={Quaternion.Angle(restingRight, rightWrist.rotation):F1} deg, visual error={Quaternion.Angle(rightWrist.rotation, rig.RightVisualHand.rotation):F2} deg");
            if (startedLeft || startedRight) shots.Full("Extended", forward + up * .26f);
            if (cinematic && startedLeft && startedRight && reached)
            {
                var section = (Transform)rigState.FindProperty("rightSegments").GetArrayElementAtIndex(4).objectReferenceValue;
                shots.Detail("Extended_Slider", section.position, forward + up * .26f, .53f);
                gameplay.Full("Extended", forward + up * .26f);
            }
            arms.RetractAll();
            bool rest = await Wait(() => arms.AreOriginalArmsResting, 12);
            log($"RETREAT | both arms resting={rest} | {arms.Status}");
            if (!rest) return;

            Vector3 near = nativeRight.position + right * .19f + forward * .21f + up * .11f;
            bool gripReach = arms.TryReach(near, Side.Right);
            if (gripReach && await Wait(() => arms.RightContactConfirmed, 5))
            {
                if (cinematic)
                {
                    shots.Full("Bent", forward + right * .46f + up * .2f);
                    gameplay.Full("Bent", forward + right * .29f + up * .13f);
                }
                var tip = rig.RightVisualHand.Find("R_Finger_1_BendPivot/R_Finger_1_Tip");
                var openTip = tip.localRotation;
                bool pinch = arms.SetNativeGrip(.85f, .016f, Vector3.zero);
                await Wait(() => arms.NativeGripSettled, 3);
                hand = HandBounds(rig.RightVisualHand);
                shots.Detail("Gripping", hand.center, forward + right * .5f + up * .2f, hand.extents.magnitude * 1.65f);
                gameplay?.Detail("Gripping", hand.center, forward + right * .3f + up * .2f, hand.extents.magnitude * 1.65f);
                log($"GRIP | original right hand pinch authorized={pinch} | closure={arms.VisualGripClosure(Side.Right):F3} | visible index distal flexion={Quaternion.Angle(openTip, tip.localRotation):F1} deg | held gameplay object=false");
            }
            arms.RetractRight();
            await Wait(() => arms.AreOriginalArmsResting, 9);
            if (arms.AreOriginalArmsResting && arms.TryReach(nativeLeft.position - right * .7f + up * .55f, Side.Left))
            {
                await Task.Delay(120);
                arms.RetractLeft();
                log($"INTERRUPT | original left arm safely returned={await Wait(() => arms.AreOriginalArmsResting, 9)} | {arms.Status}");
            }
            if (manager && arms.AreOriginalArmsResting && await Wait(() => executive.ActiveLevelManager == manager, 8))
                await TryWorkbenchEvidence(manager, executive, arms, log, gameplay, forward, up);
            else log("BLOCKED Workbench context or resting arms unavailable.");
            log((SaveState() == original ? "PASS " : "FAIL ") + "Player progression checkpoint digest matched.");

            bool Reach(Side side, Transform origin, Vector3 outside, out Vector3 goal)
            {
                foreach (float part in new[] { .99f, .86f, .62f, .4f })
                foreach (float height in new[] { .7f, .94f })
                {
                    goal = origin.position + (outside * .72f + up * height + forward * .14f).normalized * (part * arms.MaximumReach);
                    if (arms.TryReach(goal, side)) return true;
                }
                goal = origin.position;
                return false;
            }
        }

        private static async Task TryWorkbenchEvidence(LevelGamePlayManager manager, SparkProExecutive executive, SparkTelescopicArms arms,
            Action<string> log, Shots gameplay, Vector3 forward, Vector3 up)
        {
            using var settings = new SerializedObject(manager);
            settings.FindProperty("enforceProgressionAccess").boolValue = false;
            settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var hub = executive.GetComponent<SparkEngineeringControlHub>();
            var native = executive.GetComponent<SparkNativeWireDirector>();
            if (hub && native && await Start(1))
            {
                await VerifyOneWire(manager, executive, hub, native, arms, log);
                if (!arms.AreOriginalArmsResting) return;
                if (gameplay != null)
                {
                    gameplay.Full("Workbench", forward + up * .16f);
                    var flight = executive.GetComponent<SparkV5FlightController>();
                    if (flight)
                    {
                        executive.Ask("spark take off");
                        log("FLIGHT takeoff | " + executive.LastAnswer);
                        bool hover = await Wait(() => flight.IsFlying && !flight.IsMoving && flight.LastOperationSucceeded, 12);
                        if (hover) gameplay.Full("Flight", forward + up * .14f);
                        executive.Ask("spark land");
                        bool landed = await Wait(() => !flight.IsFlying && !flight.IsMoving, 12);
                        log($"FLIGHT | stable hover={hover} | safely landed={landed} | {flight.FlightStatus}");
                        if (!landed) return;
                    }
                }
            }
            if (!await Start(2)) { log("BLOCKED Level 2 native workbench could not be prepared."); return; }
            var layout = manager.LayoutLoader.ActiveLayout;
            int topology = manager.CircuitSystem.TopologyVersion;
            var target = layout.GetComponentInChildren<SparkResistor>();
            if (target && executive.ActiveSelectionController.SelectLayoutTarget(layout, target))
            {
                executive.Ask("spark ability fusion atlas");
                log("ATLAS launch | " + executive.LastAnswer);
                if (gameplay != null)
                {
                    await Wait(() => !arms.AreOriginalArmsResting, 4);
                    bool reachedRest = await Wait(() => arms.AreOriginalArmsResting, 14);
                    await Task.Delay(250);
                    executive.Ask("spark ability fusion status");
                    log($"ATLAS normal | original rest={reachedRest} | topology unchanged={topology == manager.CircuitSystem.TopologyVersion} | {executive.LastAnswer.Replace('\n', '/')}");
                    if (!reachedRest) return;
                    executive.Ask("spark ability fusion atlas");
                    if (!await Wait(() => !arms.AreOriginalArmsResting, 4)) { log("ATLAS interrupted approach did not start."); return; }
                }
                else
                    await Task.Delay(2500);
                executive.Ask("spark ability fusion status");
                log("ATLAS during | " + executive.LastAnswer.Replace('\n', '/'));
                executive.Ask("spark ability fusion cancel");
                executive.Ask("spark ability fusion status");
                log("ATLAS cancel | " + executive.LastAnswer.Replace('\n', '/'));
                bool restored = await Wait(() => arms.AreOriginalArmsResting, 9);
                log($"ATLAS finished | original rest={restored} | topology unchanged={topology == manager.CircuitSystem.TopologyVersion} | {arms.LastError}");
            }

            async Task<bool> Start(int number)
            {
                int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                return manager.StartLevel(slot) && await Wait(() => manager.ActiveLevel &&
                    manager.ActiveLevel.LevelNumber == number && manager.LayoutLoader.ActiveLayout, 12);
            }
        }

        private static async Task VerifyOneWire(LevelGamePlayManager manager, SparkProExecutive executive,
            SparkEngineeringControlHub hub, SparkNativeWireDirector native, SparkTelescopicArms arms, Action<string> log)
        {
            var originalMode = hub.Mode;
            executive.Ask("spark assisted mode");
            executive.Ask("spark suggest next wire");
            log("WIRE saved review | " + executive.LastAnswer);

            var definition = manager.ActiveLevel;
            var prefab = manager.LayoutLoader.ActiveSourcePrefab;
            var layout = manager.LayoutLoader.ActiveLayout;
            var cache = typeof(SparkEngineeringControlHub).GetField("loadedPlans", BindingFlags.Instance | BindingFlags.NonPublic);
            var previous = cache?.GetValue(hub);
            SparkNativeWiringPlan temporary = null;
            try
            {
                if (hub.PendingStep == "None")
                {
                    if (!SparkUniversalConstructionEditor.TryReadMissionWires(definition, prefab, out var wires, out string evidence, out string reason) ||
                        cache == null || wires.Length == 0)
                    { log("BLOCKED The isolated authored wire could not be resolved. " + reason); return; }
                    temporary = ScriptableObject.CreateInstance<SparkNativeWiringPlan>();
                    temporary.LoadDraft(new SparkNativeWiringPlan.RecordedDraft
                    { levelNumber = definition.LevelNumber, layoutName = prefab.name, wires = new[] { wires[0] } });
                    if (!temporary.TryApprove("Isolated V5.1 Play Mode visual regression", evidence, out reason) ||
                        !temporary.ReviewAuthoredRevision(definition, prefab, out reason))
                    { log("BLOCKED Isolated native wire review failed. " + reason); return; }
                    cache.SetValue(hub, new[] { temporary });
                    log("WIRE temporary review | one wire from the current authored mission | saved plans untouched");
                    executive.Ask("spark suggest next wire");
                }
                log("WIRE reviewed suggestion | " + executive.LastAnswer);
                var ids = hub.PendingStep.Split(new[] { " -> " }, StringSplitOptions.None);
                if (ids.Length != 2 || !layout.SceneBindings.TryResolveLivePair(layout, ids[0], ids[1], out var source, out var destination, out _))
                { log("BLOCKED No reviewed Assisted native wire could be resolved."); return; }

                foreach (var supply in layout.GetComponentsInChildren<SparkPowerSupply>(true).Where(item => item.IsOutputActive))
                {
                    var input = new SparkInteractionContext(executive, supply, SparkInteractionType.Toggle,
                        SparkToolType.Select, supply.transform.position, Vector3.up, default, supply.gameObject);
                    if (!supply.SetOutput(false, input).Succeeded)
                    { log("BLOCKED Fixture could not isolate power through the native supply."); return; }
                    log("WIRE preparation | fixture turned off an active supply via the native interaction API");
                }
                bool before = manager.CircuitSystem.HasConnectionBetween(source, destination);
                executive.Ask("spark approve suggested wire");
                log("WIRE assisted approval | " + executive.LastAnswer);
                var cinematic = executive.GetComponent<SparkNativeWireCinematic>();
                bool held = false;
                bool ended = await Wait(() =>
                {
                    held |= cinematic && cinematic.TryGetHeldCableGrip(out _);
                    return !native.IsBusy && !hub.IsExecuting;
                }, 60);
                if (!ended) { hub.CancelAutomation(); await Wait(() => !native.IsBusy && arms.AreOriginalArmsResting, 8); }
                log($"WIRE result | native held cable={held} | new native edge={!before && manager.CircuitSystem.HasConnectionBetween(source, destination)} | original arms resting={arms.AreOriginalArmsResting} | phase={hub.Phase} | {native.LastStatus}");
            }
            finally
            {
                if (temporary)
                {
                    if (hub.IsExecuting) hub.CancelAutomation();
                    cache.SetValue(hub, previous);
                    Object.Destroy(temporary);
                }
                hub.SelectMode(originalMode);
            }
        }

        private static Bounds HandBounds(Transform hand)
        {
            var box = new Bounds(hand.position, Vector3.one * .05f);
            foreach (var renderer in hand.GetComponentsInChildren<Renderer>(false))
                if (renderer.enabled) box.Encapsulate(renderer.bounds);
            return box;
        }

        private static async Task<bool> Wait(Func<bool> probe, float seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (!probe() && Time.realtimeSinceStartupAsDouble < until) await Task.Delay(50);
            return probe();
        }

        private sealed class Shots : IDisposable
        {
            private readonly SparkRobotVisualRig rig;
            private readonly string path;
            private readonly Camera camera;
            private readonly GameObject lights;
            private readonly Vector3 up;
            private readonly int layer;
            private readonly bool studio;

            internal Shots(SparkRobotVisualRig rig, string folder, string set, Vector3 up, Vector3 front, Vector3 side, bool studio = true)
            {
                this.rig = rig;
                this.up = up;
                this.studio = studio;
                path = Path.Combine(folder, "Screenshots", set);
                Directory.CreateDirectory(path);
                var sceneLayers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Select(r => r.gameObject.layer).ToHashSet();
                layer = Enumerable.Range(0, 32).Reverse().First(i => !sceneLayers.Contains(i));
                camera = new GameObject("Spark visual inspection camera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
                if (Camera.main) camera.CopyFrom(Camera.main);
                camera.enabled = false;
                camera.orthographic = true;
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 150f;
                if (!studio) return;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.048f, .078f, .124f);
                camera.cullingMask = 1 << layer;
                lights = new GameObject("Spark visual inspection lights") { hideFlags = HideFlags.HideAndDontSave };
                AddLight("Key", front + up - .5f * side, new Color(1f, .98f, .95f), 1.02f);
                AddLight("Fill", -side + .4f * up, new Color(.57f, .75f, 1f), .46f);
                AddLight("Rim", -front + up + side, new Color(.43f, .81f, 1f), .9f);
            }

            private void AddLight(string label, Vector3 direction, Color color, float intensity)
            {
                var light = new GameObject(label).AddComponent<Light>();
                light.transform.SetParent(lights.transform);
                light.transform.rotation = Quaternion.LookRotation(-direction.normalized, up);
                light.type = LightType.Directional;
                light.cullingMask = 1 << layer;
                light.color = color;
                light.intensity = intensity;
            }

            internal void Full(string name, Vector3 direction)
            {
                Vector3 axis = direction.normalized;
                Vector3 viewRight = Vector3.Cross(up, axis).normalized;
                Vector3 viewUp = Vector3.Cross(axis, viewRight).normalized;
                var points = Visible().SelectMany(renderer => Corners(renderer.bounds)).ToArray();
                float Min(Vector3 a) => points.Min(p => Vector3.Dot(p, a));
                float Max(Vector3 a) => points.Max(p => Vector3.Dot(p, a));
                Vector3 center = viewRight * ((Min(viewRight) + Max(viewRight)) * .5f) + viewUp * ((Min(viewUp) + Max(viewUp)) * .5f) + axis * ((Min(axis) + Max(axis)) * .5f);
                float size = Mathf.Max((Max(viewUp) - Min(viewUp)) * .57f, (Max(viewRight) - Min(viewRight)) * .43f);
                Detail(name, center, direction, size);
            }

            private static IEnumerable<Vector3> Corners(Bounds b)
            {
                for (int i = 0; i < 8; i++)
                    yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            }

            private IEnumerable<Renderer> Visible() => rig.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && (!r.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh));

            internal void Detail(string name, Vector3 position, Vector3 direction, float size)
            {
                var frame = RenderTexture.GetTemporary(1280, 896, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
                var old = RenderTexture.active;
                var layers = studio ? Visible().Select(r => r.gameObject).Distinct().Select(go => (go, go.layer)).ToArray() : Array.Empty<(GameObject, int)>();
                Texture2D picture = null;
                try
                {
                    foreach (var (go, _) in layers) go.layer = layer;
                    camera.orthographicSize = size;
                    camera.transform.position = position + direction.normalized * (studio ? Mathf.Max(5f, size * 4f) : 1.05f);
                    camera.transform.LookAt(position, up);
                    camera.targetTexture = frame;
                    camera.Render();
                    RenderTexture.active = frame;
                    picture = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
                    picture.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                    picture.Apply();
                    File.WriteAllBytes(Path.Combine(path, name + ".png"), picture.EncodeToPNG());
                }
                finally
                {
                    foreach (var (go, original) in layers) go.layer = original;
                    camera.targetTexture = null;
                    RenderTexture.active = old;
                    RenderTexture.ReleaseTemporary(frame);
                    if (picture) Object.Destroy(picture);
                }
            }

            public void Dispose()
            {
                if (camera) Object.Destroy(camera.gameObject);
                if (lights) Object.Destroy(lights);
            }
        }
    }
}
#endif
