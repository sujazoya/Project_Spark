#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.DesignB;
using ProjectSpark.SparkV5.Pro;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.FinalCharacter.Editor
{
    internal static partial class SparkFinalNativeReplay
    {
        private const string DesignBMenu = "Project Spark/Design B/";
        private const string DesignBEvidence = "Reports/Spark_Final_Character/DesignB_Final";

        [MenuItem(DesignBMenu + "07 - Audit Production V5 Rig")]
        private static void AuditDesignB()
        {
            var rig = Selection.activeTransform ? Selection.activeTransform.GetComponentInParent<SparkFinalRig>() : null;
            if (!rig)
            {
                var candidates = Object.FindObjectsByType<SparkFinalRig>(FindObjectsSortMode.None);
                if (candidates.Length == 1) rig = candidates[0];
            }
            bool passed = SparkFinalDesignB.TryResolve(rig, out var pools, out string reason);
            if (passed) Debug.Log($"[Design B] {reason}. Moving renderers L/R {pools[0].Length}/{pools[1].Length}.", rig);
            else Debug.LogWarning("[Design B] " + reason, rig);
        }

        [MenuItem(DesignBMenu + "08 - Verify Production Sleeves in Play Mode")]
        private static void ReplayDesignB() => Enter("design-b");

        [MenuItem(DesignBMenu + "09 - Install Production Sleeve Candidate")]
        private static void InstallDesignB()
        {
            var rig = Selection.activeTransform ? Selection.activeTransform.GetComponentInParent<SparkFinalRig>() : null;
            if (!rig || EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null ||
                rig.gameObject.scene.path != MainMenu)
            {
                Debug.LogWarning("[Design B] Select the original Spark character in the saved MainMenu scene.");
                return;
            }
            if (!SparkFinalDesignB.TryResolve(rig, out _, out string reason))
            {
                Debug.LogWarning("[Design B] " + reason, rig);
                return;
            }
            if (rig.GetComponent<SparkFinalDesignB>()) return;
            const string path = "Assets/ProjectSpark/DesignB/DesignB_Graphite_Rubber.mat";
            var rubber = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!rubber)
            {
                rubber = CreateDesignBRubber();
                AssetDatabase.CreateAsset(rubber, path);
            }
            var sleeves = Undo.AddComponent<SparkFinalDesignB>(rig.gameObject);
            sleeves.Configure(rubber, Camera.main, false);
            EditorUtility.SetDirty(sleeves);
            EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
            Debug.Log("[Design B] Sleeve candidate installed. Disable or remove the component to restore the original V5 rendering.", sleeves);
        }

        private static Material CreateDesignBRubber()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit shader is unavailable.");
            var material = new Material(shader) { name = "Design B Graphite Rubber" };
            material.SetColor("_BaseColor", new Color(.085f, .10f, .12f));
            material.SetFloat("_Metallic", .02f);
            material.SetFloat("_Smoothness", .32f);
            return material;
        }

        [MenuItem(DesignBMenu + "10 - Record Fixed-Camera Native Demonstration")]
        private static void RecordDesignB() => Enter("design-b-visual");

        private static async Task RecordDesignBGrip(SparkProExecutive executive, string directory, Action<string> log)
        {
            var rig = executive.GetComponent<SparkFinalRig>();
            var visual = rig ? rig.GetComponent<SparkFinalDesignB>() : null;
            await WaitForFlight(() => visual && visual.Left && visual.Right && visual.Left.IsValid && visual.Right.IsValid &&
                rig.nativeArms.AreOriginalArmsResting, "production sleeves and original hands", 12f);
            Vector3 front = Vector3.ProjectOnPlane(rig.face.display.transform.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, front);
            Vector3 view = (front + side * .18f + Vector3.up * .30f).normalized;
            Vector3 center = (rig.left.hand.position + rig.right.hand.position) * .5f + front * .28f + Vector3.up * .13f;
            var material = new Material(visual.Left.SleeveRenderer.sharedMaterial);
            try
            {
                // Only the isolated verification carrier gets a high-contrast inlay for the grip shot.
                material.SetColor("_BaseColor", new Color(.68f, .27f, .052f));
                material.SetFloat("_Smoothness", .27f);
                material.DisableKeyword("_NORMALMAP");
                using var recording = new ReviewRecording(rig, directory, "Dual-hand-carrier",
                    () => center, 1.30f, 0f, fixedView: true, viewDirection: view, orthographicSize: .56f);
                int samples = 0;
                var operation = SparkCooperativeHandVerification.Run(executive, directory, log, material, contact =>
                    CapturePosition(directory, "Native-dual-grip", contact, view, Vector3.up, 1.15f, 0f, .38f));
                while (!operation.IsCompleted)
                {
                    if (rig.nativeArms.IsActive)
                    {
                        if (!visual.Left.IsValid || !visual.Right.IsValid)
                            throw new InvalidOperationException("The original cooperative hand replay used a sleeve fallback.");
                        samples++;
                    }
                    await Task.Yield();
                }
                await operation;
                if (samples == 0 || !File.Exists(Path.Combine(directory, "Native-dual-grip.png")))
                    throw new InvalidOperationException("The cooperative grip angle was not recorded.");
                log($"PASS Fixed-camera cooperative carrier shot, {samples} owned sleeve samples with no fallback.");
            }
            finally { Object.Destroy(material); }
        }

        private static async Task VerifyDesignB(SparkProExecutive executive, Action<string> log, bool fixedShots = false)
        {
            string directory = Path.Combine(DesignBEvidence, "PlayMode_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(directory);
            log("DESIGN B | " + directory);
            var rig = executive.GetComponent<SparkFinalRig>();
            await WaitForFlight(() => rig && rig.nativeArms && rig.nativeArms.BindRig() && rig.HasStableRestPose,
                "production arm drivers and stable rest", 15f);
            if (!SparkFinalDesignB.TryResolve(rig, out var pools, out string reason)) throw new InvalidOperationException(reason);
            var arms = rig.nativeArms;
            var pivots = new[] { rig.left.elbowDriver.parent, rig.left.elbowDriver, rig.left.wristDriver,
                rig.right.elbowDriver.parent, rig.right.elbowDriver, rig.right.wristDriver };
            var scales = pivots.Select(pivot => pivot.localScale).ToArray();
            var wristRest = new[] { rig.left.wristDriver.localRotation, rig.right.wristDriver.localRotation };
            var wristTravel = new float[2];
            log($"PASS {reason}. Reach setting {arms.MaximumReach:F3} m. Moving renderers L/R {pools[0].Length}/{pools[1].Length}.");
            var lods = rig.character.OriginalModelRoots.ToArray();
            log($"LOD audit: {lods.Length} original model roots; {rig.character.RigCount} bound rig groups.");
            foreach (var lod in lods)
                if (lod) log($"LOD | {lod.name} | active {lod.gameObject.activeInHierarchy} | instance {lod.GetInstanceID()}");

            var existing = rig.GetComponent<SparkFinalDesignB>();
            var visual = existing ? existing : rig.gameObject.AddComponent<SparkFinalDesignB>();
            Material rubberOverride = null;
            if (!existing)
            {
                rubberOverride = CreateDesignBRubber();
                visual.Configure(rubberOverride, Camera.main, true);
            }
            using var samples = new StreamWriter(Path.Combine(directory, "Motion.csv"));
            samples.WriteLine("Stage,Frame,Hand,NativeOwned,Valid,LengthM,DepthM,BendRadiusM,MeridianDeviation,Extension,Compression,WristFromRestDeg,ShoulderErrorM,WristErrorM,Vertices,Fallback,ScaleChanged");
            using var timing = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Spark.DesignB.MeshUpdate", 512);
            using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 512);
            int frame = -1, total = 0, invalid = 0, active = 0, maximumVertices = 0, meshErrors = 0;
            float seam = 0f, strain = -1f, reach = 0f;
            var extensions = new List<float>();
            var compressions = new List<float>();
            float tightest = float.PositiveInfinity;
            Application.logMessageReceived += CountUploadErrors;
            try
            {
                try
                {
                    await WaitForFlight(() => visual.Left && visual.Right && visual.Left.IsValid && visual.Right.IsValid,
                        "both authored sleeve attachments", 8f);
                }
                catch (TimeoutException error)
                {
                    throw new TimeoutException($"{error.Message}. {visual.BindingStatus}. L: {visual.Left?.Status}. R: {visual.Right?.Status}", error);
                }
                visual.Left.measureMeridianDeviation = true;
                visual.Right.measureMeridianDeviation = true;
                log("Signed fold diagnostics enabled on both live sleeves for this replay.");
                var forward = Vector3.ProjectOnPlane(rig.face.display.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .5f) forward = executive.transform.forward;
                var right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 Center() => (rig.VisibleShoulder(rig.left) + rig.VisibleShoulder(rig.right) + rig.left.hand.position + rig.right.hand.position) * .25f;
                var atRest = Center();
                if (fixedShots)
                {
                    await Hold("quiet natural rest", .65f);
                    atRest = (rig.face.display.bounds.center + handsCenterAtRest()) * .5f;
                    const float restSize = .94f;
                    Vector3 handsCenterAtRest() => (rig.left.hand.position + rig.right.hand.position) * .5f;
                    CapturePosition(directory, "Front-orthographic", atRest, forward, Vector3.up, 1.8f, 0f, restSize);
                    CapturePosition(directory, "Side-orthographic", atRest, right, Vector3.up, 1.75f, 0f, restSize);
                    CapturePosition(directory, "Rear-orthographic", atRest, -forward, Vector3.up, 1.30f, 0f, restSize);
                    var handsCenter = (rig.left.hand.position + rig.right.hand.position) * .5f - Vector3.up * .14f;
                    CapturePosition(directory, "Resting-hands", handsCenter, (forward + right * .18f).normalized,
                        Vector3.up, 1.3f, .07f, .52f);
                    MeasureDiameter("rest", visual.Left);
                    MeasureDiameter("rest", visual.Right);
                    var leftMaterial = visual.Left.SleeveRenderer.sharedMaterial;
                    if (!leftMaterial.GetTexture("_BumpMap") || !leftMaterial.IsKeywordEnabled("_NORMALMAP"))
                        throw new InvalidOperationException("The saved graphite material has no imported micro-normal.");
                    var baseline = new Material(leftMaterial);
                    try
                    {
                        baseline.SetColor("_BaseColor", new Color(.085f, .10f, .12f));
                        baseline.SetFloat("_Smoothness", .32f);
                        baseline.DisableKeyword("_NORMALMAP");
                        var rightMaterial = visual.Right.SleeveRenderer.sharedMaterial;
                        visual.Left.SleeveRenderer.sharedMaterial = baseline;
                        visual.Right.SleeveRenderer.sharedMaterial = baseline;
                        try
                        {
                            CapturePosition(directory, "Material-before", Center(), (right + forward * .2f).normalized,
                                Vector3.up, 1.2f, .13f, .41f);
                        }
                        finally
                        {
                            visual.Left.SleeveRenderer.sharedMaterial = leftMaterial;
                            visual.Right.SleeveRenderer.sharedMaterial = rightMaterial;
                        }
                        CapturePosition(directory, "Material-after", Center(), (right + forward * .2f).normalized,
                            Vector3.up, 1.2f, .13f, .41f);
                    }
                    finally { Object.Destroy(baseline); }
                }
                else
                {
                    CapturePosition(directory, "01-Front-rest", atRest, forward, Vector3.up, 2.1f, .12f);
                    CapturePosition(directory, "02-Rear-quarter-rest", atRest, (-forward + right*1.5f).normalized, Vector3.up, 1.35f, .24f);
                    CapturePosition(directory, "03-Left-rest", atRest, -right, Vector3.up, 2.1f, .12f);
                    CapturePosition(directory, "04-Right-rest", atRest, right, Vector3.up, 2.1f, .12f);
                    CapturePosition(directory, "05-Top-rest", atRest, (forward + Vector3.up * 3f).normalized, Vector3.up, 2.4f, .10f);
                    CapturePosition(directory, "06-Shoulder-close", rig.VisibleShoulder(rig.left), (forward - right).normalized, Vector3.up, .77f, .14f);
                    CapturePosition(directory, "07-Wrist-hand-close", rig.right.hand.position, (forward + right).normalized, Vector3.up, .69f, .12f);
                }

                var expectedLegacy = new bool[2][];
                visual.enabled = false;
                expectedLegacy[0] = pools[0].Select(renderer => renderer.enabled).ToArray();
                expectedLegacy[1] = pools[1].Select(renderer => renderer.enabled).ToArray();
                if (expectedLegacy.Any(pool => !pool.Any(state => state)) || visual.Left.SleeveRenderer.enabled || visual.Right.SleeveRenderer.enabled)
                    throw new InvalidOperationException("Disabling the presentation did not restore the existing renderer state.");
                visual.enabled = true;
                await WaitForFlight(() => visual.Left.IsValid && visual.Right.IsValid, "restored sleeve ownership", 5f);
                if (pools.Any(pool => pool.Any(renderer => renderer.enabled))) throw new InvalidOperationException("Duplicate visible arm rendering.");
                log("PASS Renderer fallback and reacquisition preserved both original link pools.");

                if (fixedShots)
                {
                    using (Fixed("01-Front-short-and-tight", atRest + forward * .20f, forward, 2.0f, .12f, .92f))
                    {
                        await Hold("front rest", 1.10f);
                        await Reach(Side.Left, "left short", -.16f, .22f, .34f);
                        await Reach(Side.Right, "right medium", .28f, .30f, .67f);
                        await Reach(Side.Left, "left upward", -.30f, .65f, .43f);
                    }

                    using (Fixed("02-Rear-rest", atRest, -forward, 1.30f, 0f, .90f))
                        await Hold("rear rest", 1.6f);

                    // Keep the side camera fixed from extension through final withdrawal.
                    var rArm = rig.right;
                    Vector3 side = Vector3.Dot(rig.VisibleShoulder(rArm) - atRest, right) >= 0f ? right : -right;
                    Vector3 end = rArm.shoulder.position + right * .52f + Vector3.up * .48f + forward * 5.85f;
                    Vector3 mid = (rig.VisibleShoulder(rArm) + end) * .5f;
                    using (var wide = Fixed("03-Side-maximum-reach-and-retraction", mid, side, 2.0f, .23f, 2.15f))
                        await Reach(Side.Right, "right full-reach attempt", .52f, .48f, 5.85f, wide);

                    using (Fixed("04-Dual-hand-grip-and-placement", atRest + forward * .13f, (forward + right * .28f).normalized,
                        1.8f, .40f, .69f))
                        await Cooperate();

                    var performer = executive.GetComponent<SparkNativeWireCinematic>();
                    if (!performer) throw new InvalidOperationException("The original native wire performer is unavailable.");
                    var wiring = ProjectSpark.SparkV5.Pro.Editor.SparkWorkstationVerification.Verify(21, log,
                        forge: true, canonicalCommands: true,
                        afterVerified: () => VerifyExtraction(executive, performer, rig, directory, log));
                    var manager = executive.ActiveLevelManager;
                    await WaitForFlight(() => wiring.IsCompleted || manager.ActiveLevel &&
                        manager.ActiveLevel.LevelNumber == 21 && manager.LayoutLoader.ActiveBindings,
                        "authored wiring camera targets", 20f);
                    if (wiring.IsCompleted) await wiring;

                    // Frame the authored terminal group. Spark changes position across native wiring steps.
                    var bindings = manager.LayoutLoader.ActiveBindings;
                    var terminals = new[] { "Battery_positive", "SwitchInput", "R_CHARGE_Input",
                        "LCD_Terminal_B", "C_STORE_Output" }.Select(id =>
                    {
                        if (!bindings.TryGetTerminal(id, out var terminal) || !terminal)
                            throw new InvalidOperationException("The wiring shot cannot resolve authored terminal " + id);
                        return terminal.transform.position;
                    }).ToArray();
                    Vector3 bench = terminals.Aggregate(Vector3.zero, (sum, point) => sum + point) / terminals.Length;
                    // Fit the authored terminal group in camera coordinates with a small bezel around the work.
                    Vector3 wireView = (forward + right * .27f + Vector3.up * .78f).normalized;
                    Vector3 horizontal = Vector3.Cross(Vector3.up, wireView).normalized;
                    Vector3 vertical = Vector3.Cross(wireView, horizontal);
                    float width = terminals.Max(point => Mathf.Abs(Vector3.Dot(point - bench, horizontal)));
                    float height = terminals.Max(point => Mathf.Abs(Vector3.Dot(point - bench, vertical)));
                    float wireSize = Mathf.Max(.92f, (width + .25f) / (16f / 9f), height + .25f);
                    float wireDistance = terminals.Max(point => Vector3.Dot(point - bench, wireView)) + 1.85f;
                    using (var wireCamera = Fixed("05-Native-wiring", bench, wireView, wireDistance, 0f, wireSize))
                    {
                        if (terminals.Any(point => !wireCamera.Contains(point)))
                            throw new InvalidOperationException("The fixed wiring camera clipped an authored terminal.");
                        bool capturedContact = false;
                        while (!wiring.IsCompleted)
                        {
                            Observe("native wiring and recovery");
                            if (!capturedContact && performer.Stage == SparkNativeWireCinematic.CableStage.Inserting)
                            {
                                capturedContact = true;
                                Vector3 contact = (rig.right.thumbTip.position + rig.right.indexTip.position) * .5f;
                                CapturePosition(directory, "Native-wiring-contact", contact, wireView,
                                    Vector3.up, 1.05f, 0f, .38f);
                            }
                            await Task.Yield();
                        }
                        await wiring;
                        await Hold("wiring retraction", .75f);
                    }
                    await VerifyDesignBQuality(rig, log);
                    CapturePosition(directory, "Full-retraction-orthographic", (rig.face.display.bounds.center + (rig.left.hand.position + rig.right.hand.position) * .5f) * .5f,
                        forward, Vector3.up, 1.8f, 0f, .90f);
                }
                else using (var recording = new ReviewRecording(rig, directory, "Design-B-native-motion", Center, 1.85f, .30f))
                {
                    await Reach(Side.Left, "left short", -.16f, .22f, .34f);
                    await Reach(Side.Right, "right medium", .28f, .30f, .67f);
                    await Reach(Side.Left, "left upward", -.30f, .65f, .43f);
                    await Reach(Side.Right, "right long", .42f, .43f, 1.27f);
                    await Reach(Side.Left, "left far", -.48f, .65f, 2.34f);
                    await Reach(Side.Right, "right full-reach attempt", .52f, .48f, 5.85f);

                    await Cooperate();
                }
                CapturePosition(directory, "20-Full-retraction", Center(), forward, Vector3.up, 2.1f, .1f);
                string deformation = strain < 0f ? "diagnostics disabled" : strain.ToString("P2");
                log($"Sleeve evidence: {total} arm samples, {active} native-owned, {invalid} fallback. Maximum path {reach:F4} m, vertices {maximumVertices}, sampled meridian deviation {deformation}, end-ring gap {seam:F7} m.");
                log($"Per-arm-frame peak extension {Distribution(extensions)}, compression {Distribution(compressions)}, tightest measured radius {tightest:F4} m.");
                log($"Native wrist rotation from rest L/R: {wristTravel[0]:F1}°/{wristTravel[1]:F1}°.");
                log($"Sleeve mesh upload errors: {meshErrors}.");
                log("Sleeve marker (combined per frame): " + Profile(timing, .000001, "ms") + ". Whole-frame GC: " + Profile(allocations, 1, "bytes") + ".");
                if (total < 60 || active < 40 || seam > .0001f || meshErrors != 0)
                    throw new InvalidOperationException("Insufficient continuous sleeve evidence, seam error or mesh upload failure.");
                if (invalid > 0)
                {
                    if (fixedShots) throw new InvalidOperationException("A demonstration pose used the original sleeve fallback.");
                    log("OPEN Some native poses selected the original V5 visual fallback.");
                }

                ReviewRecording Fixed(string name, Vector3 target, Vector3 direction, float distance, float elevation, float size)
                {
                    return new ReviewRecording(rig, directory, name, () => target, distance, elevation,
                        fixedView: true, viewDirection: direction, orthographicSize: size);
                }

                async Task Hold(string stage, float seconds)
                {
                    float until = Time.realtimeSinceStartup + seconds;
                    await WaitForFlight(() => Time.realtimeSinceStartup >= until, stage, seconds + 4f, () => Observe(stage));
                }

                async Task Cooperate()
                {
                    var cooperative = SparkCooperativeHandVerification.Run(executive, directory, log);
                    while (!cooperative.IsCompleted)
                    {
                        Observe("cooperative");
                        await Task.Yield();
                    }
                    await cooperative;
                }

                void MeasureDiameter(string stage, SparkDesignBBellows sleeve)
                {
                    var points = sleeve.GeneratedMesh.vertices;
                    int radial = sleeve.ActiveRadialSegments;
                    int stride = radial + 1;
                    float maximum = 0f;
                    for (int row = 0; row < points.Length; row += stride)
                        for (int j = 0; j < radial / 2; j++)
                        {
                            Vector3 chord = points[row + j + radial / 2] - points[row + j];
                            maximum = Mathf.Max(maximum, sleeve.transform.TransformVector(chord).magnitude);
                        }
                    log($"Orthographic thickness | {stage} | {sleeve.name} | maximum opposite-ring chord {maximum * 1000f:F1} mm.");
                }

                async Task Reach(Side side, string stage, float lateral, float height, float depth, ReviewRecording wide = null)
                {
                    var arm = rig.GetArm(side == Side.Left);
                    var target = arm.shoulder.position + right * lateral + Vector3.up * height + forward * depth;
                    if (!arms.TryReach(target, side))
                    {
                        log($"OPEN {stage}: {arms.LastError}");
                        return;
                    }
                    try
                    {
                        float deadline = Time.realtimeSinceStartup + arms.ReachTimeoutSeconds;
                        while (!(side == Side.Left ? arms.LeftContactConfirmed : arms.RightContactConfirmed) &&
                            arms.OwnsPose(side) && Time.realtimeSinceStartup < deadline)
                        {
                            Observe(stage);
                            await Task.Yield();
                        }
                        bool contact = side == Side.Left ? arms.LeftContactConfirmed : arms.RightContactConfirmed;
                        float reachFromSeam = Vector3.Distance(rig.VisibleShoulder(arm), arm.hand.position);
                        log($"{(contact ? "PASS" : "OPEN")} {stage}: native contact {contact}, reach {reachFromSeam:F3} m, {arms.LastError}");
                        if (fixedShots && !contact) throw new InvalidOperationException(stage + ": " + arms.LastError);
                        if (contact)
                        {
                            Observe(stage);
                            if (fixedShots)
                            {
                                MeasureDiameter(stage, side == Side.Left ? visual.Left : visual.Right);
                                if (wide != null)
                                {
                                    if (!wide.Contains(rig.VisibleShoulder(arm)) || !wide.Contains(arm.hand.position) ||
                                        arm.fingerTips.Any(tip => tip && !wide.Contains(tip.position)))
                                        throw new InvalidOperationException("The fixed wide side camera clipped a reach endpoint.");
                                    Vector3 mid = (rig.VisibleShoulder(arm) + arm.hand.position) * .5f;
                                    Vector3 sideView = Vector3.Dot(rig.VisibleShoulder(arm) - Center(), right) >= 0f ? right : -right;
                                    CapturePosition(directory, "Maximum-reach-side-orthographic", mid, sideView, Vector3.up, 1.8f, .10f, 2.10f);
                                    log("PASS The fixed maximum-reach camera framed the original shoulder and wrist together.");
                                }
                                else
                                {
                                    Vector3 mid = (rig.VisibleShoulder(arm) + arm.hand.position) * .5f;
                                    float sign = Vector3.Dot(rig.VisibleShoulder(arm) - Center(), right) >= 0f ? 1f : -1f;
                                    CapturePosition(directory, "Ortho-" + stage.Replace(' ', '-'), mid,
                                        (right * sign + forward * .55f).normalized, Vector3.up, 1.55f, .09f, .62f);
                                }
                                await Hold(stage + " hold", .8f);
                            }
                            else if (stage is "left short" or "right full-reach attempt")
                                ProfileSleeve(stage, arm, side == Side.Left ? visual.Left : visual.Right, log);
                            CapturePosition(directory, "Reach-" + stage.Replace(' ', '-'), Center(), (forward + right*.68f).normalized,
                                Vector3.up, Mathf.Max(2.5f, reachFromSeam*1.55f), .22f);
                        }
                    }
                    finally
                    {
                        if (side == Side.Left) arms.RetractLeft();
                        else arms.RetractRight();
                        await WaitForFlight(() => arms.AreOriginalArmsResting, stage + " native withdrawal", 15f,
                            () => Observe(stage + " withdrawal"));
                    }
                }

                void Observe(string stage)
                {
                    if (frame == Time.frameCount) return;
                    frame = Time.frameCount;
                    bool changedScale = pivots.Where((pivot, index) => pivot.localScale != scales[index]).Any();
                    if (changedScale) throw new InvalidOperationException("A native driver scale changed during sleeve verification.");
                    Write(rig.left, visual.Left, Side.Left);
                    Write(rig.right, visual.Right, Side.Right);
                    void Write(SparkFinalRig.Arm arm, SparkDesignBBellows sleeve, Side side)
                    {
                        bool owns = arms.OwnsPose(side);
                        int vertices = sleeve.GeneratedMesh ? sleeve.GeneratedMesh.vertexCount : 0;
                        int hand = side == Side.Left ? 0 : 1;
                        float wrist = Quaternion.Angle(wristRest[hand], arm.wristDriver.localRotation);
                        if (owns) wristTravel[hand] = Mathf.Max(wristTravel[hand], wrist);
                        total++;
                        if (owns) active++;
                        if (!sleeve.IsValid) invalid++;
                        seam = Mathf.Max(seam, sleeve.ShoulderSeamError, sleeve.WristSeamError);
                        if (sleeve.IsValid && sleeve.MeasuredMeridianDeviation >= 0f && owns)
                        {
                            strain = Mathf.Max(strain, sleeve.MeasuredMeridianDeviation);
                            extensions.Add(sleeve.MeridianChange.Extension);
                            compressions.Add(sleeve.MeridianChange.Compression);
                            tightest = Mathf.Min(tightest, sleeve.MinimumBendRadius);
                        }
                        reach = Mathf.Max(reach, sleeve.CurrentLength);
                        maximumVertices = Mathf.Max(maximumVertices, vertices);
                        samples.WriteLine(FormattableString.Invariant($"{stage},{frame},{arm.side},{owns},{sleeve.IsValid},{sleeve.CurrentLength:F5},{sleeve.CurrentDepth:F5},{sleeve.MinimumBendRadius:F5},{sleeve.MeasuredMeridianDeviation:F5},{sleeve.MeridianChange.Extension:F5},{sleeve.MeridianChange.Compression:F5},{wrist:F3},{sleeve.ShoulderSeamError:F7},{sleeve.WristSeamError:F7},{vertices},{(sleeve.IsValid ? "" : sleeve.Status)},{changedScale}"));
                    }
                }
            }
            finally
            {
                Application.logMessageReceived -= CountUploadErrors;
                if (!existing && visual) { visual.enabled = false; Object.Destroy(visual); }
                if (rubberOverride) Object.Destroy(rubberOverride);
            }

            void CountUploadErrors(string message, string stack, LogType type)
            {
                if ((type == LogType.Error || type == LogType.Exception) &&
                    stack.Contains(nameof(SparkDesignBBellows.RefreshSolvedChain), StringComparison.Ordinal)) meshErrors++;
            }
        }

        private static string Distribution(List<float> samples)
        {
            if (samples.Count == 0) return "unavailable";
            samples.Sort();
            int Percentile(float p) => Mathf.Clamp(Mathf.CeilToInt(samples.Count * p) - 1, 0, samples.Count - 1);
            return $"p50 {samples[Percentile(.50f)]:P2}, p95 {samples[Percentile(.95f)]:P2}, p99 {samples[Percentile(.99f)]:P2}, max {samples[^1]:P2} ({samples.Count} samples)";
        }

        private static void ProfileSleeve(string stage, SparkFinalRig.Arm arm, SparkDesignBBellows sleeve, Action<string> log)
        {
            const int trials = 96;
            int count = arm.activeLinks + 1;
            var joints = new Vector3[count];
            var times = new long[trials];
            bool diagnostics = sleeve.measureMeridianDeviation;
            bool valid = true;
            try
            {
                sleeve.measureMeridianDeviation = false;
                long allocated = 0;
                for (int i = -12; i < trials; i++)
                {
                    // Exercise the normal mesh rebuild and upload on the accepted native chain at a fixed topology.
                    Vector3 offset = Vector3.up * ((i & 1) == 0 ? .00001f : -.00001f);
                    for (int joint = 0; joint < count; joint++) joints[joint] = arm.solver.Best[joint] + offset;
                    long memory = GC.GetAllocatedBytesForCurrentThread();
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    valid &= sleeve.RefreshSolvedChain(joints, count);
                    long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - start;
                    if (i < 0) continue;
                    allocated += GC.GetAllocatedBytesForCurrentThread() - memory;
                    times[i] = elapsed;
                }
                Array.Sort(times);
                double ms = 1000d / System.Diagnostics.Stopwatch.Frequency;
                log($"Isolated sleeve {stage}: {sleeve.GeneratedMesh.vertexCount} vertices, p50 {times[47] * ms:F3} ms, p95 {times[91] * ms:F3} ms, max {times[^1] * ms:F3} ms, managed {allocated} bytes/{trials} rebuilds, valid {valid}.");
            }
            finally
            {
                sleeve.measureMeridianDeviation = diagnostics;
                sleeve.RefreshSolvedChain(arm.solver.Best, count);
            }
            if (!valid) throw new InvalidOperationException("Isolated sleeve measurement lost visual ownership.");
        }

        private static string Profile(ProfilerRecorder recorder, double factor, string unit)
        {
            if (!recorder.Valid || recorder.Count == 0) return "unavailable";
            var values = recorder.ToArray().Select(s => s.Value).OrderBy(value => value).ToArray();
            return $"p95 {values[Math.Min(values.Length - 1, (int)(values.Length * .95))] * factor:F3} {unit} ({values.Length} samples)";
        }

        private static async Task VerifyDesignBQuality(SparkFinalRig rig, Action<string> log)
        {
            var adapter = rig.GetComponent<SparkFinalDesignB>();
            var sleeves = new[] { adapter.Left, adapter.Right };
            if (sleeves.Any(sleeve => !sleeve.useDistanceQuality || !sleeve.qualityCamera))
                throw new InvalidOperationException("Saved Design B distance quality has no camera.");
            var originalCameras = sleeves.Select(sleeve => sleeve.qualityCamera).ToArray();
            var camera = new GameObject("Design B quality measurement camera").AddComponent<Camera>();
            camera.enabled = false;
            int errors = 0;
            Application.logMessageReceived += CountUploadErrors;
            try
            {
                foreach (var sleeve in sleeves) sleeve.qualityCamera = camera;
                foreach (var (distance, distant) in new[] { (2f, false), (7f, false), (9f, true), (7f, true), (5f, false) })
                {
                    var center = (rig.VisibleShoulder(rig.left) + rig.VisibleShoulder(rig.right)) * .5f;
                    camera.transform.position = center + Vector3.up * distance;
                    int targetFrame = Time.frameCount + 3;
                    await WaitForFlight(() => Time.frameCount >= targetFrame, "Design B radial quality update", 4f);
                    foreach (var sleeve in sleeves)
                    {
                        int radial = distant ? Mathf.Min(sleeve.radialSegments, sleeve.distantRadialSegments) : sleeve.radialSegments;
                        int vertices = sleeve.GeneratedMesh ? sleeve.GeneratedMesh.vertexCount : 0;
                        if (!sleeve.IsValid || !sleeve.SleeveRenderer.enabled || sleeve.ActiveRadialSegments != radial ||
                            vertices == 0 || vertices % (radial + 1) != 0 || sleeve.WristSeamError > .0001f ||
                            sleeve.ShoulderSeamError > .0001f || sleeve.legacyArmOnlyRenderers.Any(renderer => renderer.enabled))
                            throw new InvalidOperationException($"Design B {distance:F0} m radial transition lost geometry or renderer ownership.");
                    }
                    log($"PASS Design B radial quality at {distance:F0} m: {adapter.Left.ActiveRadialSegments}/{adapter.Right.ActiveRadialSegments} segments, both cuffs attached.");
                }
                if (errors != 0) throw new InvalidOperationException($"Design B radial update emitted {errors} mesh errors.");
                log("PASS Design B distance hysteresis preserved sleeve ownership with zero mesh upload errors.");
            }
            finally
            {
                Application.logMessageReceived -= CountUploadErrors;
                for (int i = 0; i < sleeves.Length; i++) if (sleeves[i]) sleeves[i].qualityCamera = originalCameras[i];
                Object.Destroy(camera.gameObject);
            }

            void CountUploadErrors(string message, string stack, LogType type)
            {
                if ((type == LogType.Error || type == LogType.Exception) &&
                    stack.Contains(nameof(SparkDesignBBellows.RefreshSolvedChain), StringComparison.Ordinal)) errors++;
            }
        }
    }
}
#endif
