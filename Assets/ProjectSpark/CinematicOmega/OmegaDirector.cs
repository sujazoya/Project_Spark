#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using ProjectSpark.FinalCharacter;
using ProjectSpark.Gameplay;
using ProjectSpark.Measurement;
using ProjectSpark.UnifiedEngineering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectSpark.CinematicOmega
{
    public sealed class OmegaDirector
    {
        static readonly float[] angleOffsets = { 0, -24, 24, -48, 48 };
        static readonly HashSet<string> diagnosticCanvases = new(StringComparer.Ordinal)
        {
            "SparkEngineeringV14_Overlay", "SparkMissionAdvisorV15_Overlay", "SPARK_DeviceOperatorV16_Canvas",
            "Spark_AI_LiveCircuitHUD", "TRX-17 thermal endurance bench"
        };
        static readonly HashSet<string> captureControlRoots = new(StringComparer.Ordinal)
        {
            "Level Navigation", "Wall Camera Controls", "Spark Live Controls"
        };

        readonly List<Renderer> renderers = new();
        readonly List<Transform> subjects = new();
        readonly List<Canvas> hiddenCanvases = new();
        readonly List<TMP_Text> hiddenLabels = new();
        readonly Dictionary<CanvasGroup, float> hiddenControls = new();
        readonly List<CanvasGroup> temporaryControlGroups = new();
        readonly List<SparkUnifiedEngineeringCoordinator> hiddenDiagnostics = new();
        readonly RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] overlaps = new Collider[8];
        readonly Vector3[] corners = new Vector3[8];
        readonly Vector3[] panelCorners = new Vector3[4];
        readonly Light[] lights = new Light[3];

        Camera camera;
        Transform primary;
        SparkFinalRig hero;
        OmegaAngle angle;
        int mask;
        bool directed, clean, framed, sharp, faceCloseup, layoutFocus;
        string obstruction;
        float shotBegan, captureAspect, nextPresentationScan;
        Vector3 originalPosition, stagedPosition, facing;
        Quaternion originalRotation;
        float originalFov, originalOrtho;
        bool originalHdr;
        UniversalAdditionalCameraData cameraData;
        bool originalPost;
        AntialiasingMode originalAa;
        AntialiasingQuality originalAaQuality;
        GameObject presentation;
        VolumeProfile profile;
        DepthOfField depthOfField;

        public string LastProblem { get; private set; }
        public bool ShotReady { get; private set; }
        public Bounds SubjectBounds { get; private set; }

        public bool Begin(Camera cam, Transform subject, OmegaAngle mode, int collisionMask,
            bool cleanCapture = false, float aspect = 0)
        {
            End();
            LastProblem = null;
            ShotReady = false;
            directed = mode != OmegaAngle.Native;
            clean = cleanCapture;
            if (!directed && !clean) { ShotReady = true; return true; }
            if (!cam || !cam.isActiveAndEnabled || (directed && !subject))
            { LastProblem = "An active camera and a directed subject are required."; return false; }

            camera = cam;
            angle = mode;
            mask = collisionMask;
            captureAspect = aspect;
            originalPosition = cam.transform.localPosition;
            originalRotation = cam.transform.localRotation;
            originalFov = cam.fieldOfView;
            originalOrtho = cam.orthographicSize;
            originalHdr = cam.allowHDR;
            Vector3 towardsCamera = subject ? cam.transform.position - subject.position : -cam.transform.forward;
            facing = Vector3.ProjectOnPlane(towardsCamera, Vector3.up).normalized;
            if (facing.sqrMagnitude < .01f) facing = Vector3.back;
            SetFocus(subject, mode);
            try
            {
                if (clean) BeginPresentation();
                if (!directed) { ShotReady = true; return true; }
                Tick();
                return true;
            }
            catch
            {
                End();
                throw;
            }
        }

        public void SetFocus(Transform subject, OmegaAngle mode, params Transform[] details)
        {
            if (!subject) return;
            // An event cut starts at a checked position on the new subject.
            framed = false;
            ShotReady = false;
            shotBegan = Time.realtimeSinceStartup;
            primary = subject;
            angle = mode;
            subjects.Clear();
            subjects.Add(subject);
            var rig=subject.GetComponentInParent<SparkFinalRig>();
            if (!rig && subject.GetComponentInParent<SparkFinalFace>() is { } face)
                rig=face.GetComponentInParent<SparkFinalRig>();
            if (!rig)
                rig=Array.Find(UnityEngine.Object.FindObjectsByType<SparkFinalRig>(FindObjectsSortMode.None),
                    actor=>actor.isActiveAndEnabled && (actor.visualRoot==subject || actor.body==subject ||
                        (actor.face && actor.face.display && actor.face.display.transform==subject)));
            layoutFocus = subject.GetComponent<SparkLevelLayout>();
            hero = mode is OmegaAngle.Hero or OmegaAngle.Macro or OmegaAngle.Orbit or OmegaAngle.Left45 or OmegaAngle.Right45 ? rig : null;
            faceCloseup = rig && rig.face && rig.face.display && subject == rig.face.display.transform;
            if (mode == OmegaAngle.Instrument && subject.TryGetComponent(out TMP_Text displayText) && displayText.canvas)
            {
                Vector3 displayFront = Vector3.ProjectOnPlane(-displayText.canvas.transform.forward, Vector3.up);
                if (displayFront.sqrMagnitude > .005f) facing = displayFront.normalized;
            }
            if (rig && rig.body && rig.face && rig.face.display)
            {
                Vector3 front=Vector3.ProjectOnPlane(rig.face.display.bounds.center-rig.body.position,Vector3.up);
                if(front.sqrMagnitude>.005f)facing=front.normalized;
                if (!faceCloseup && mode != OmegaAngle.Hand)
                {
                    if(rig.left?.hand)subjects.Add(rig.left.hand);
                    if(rig.right?.hand)subjects.Add(rig.right.hand);
                }
            }
            foreach (Transform detail in details)
                if (detail && !subjects.Contains(detail)) subjects.Add(detail);
            renderers.Clear();
            foreach (Transform item in subjects)
                foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(false))
                    if (renderer is MeshRenderer or SkinnedMeshRenderer &&
                        (!layoutFocus || item != subject || renderer.GetComponentInParent<SparkElectronicObject>()) &&
                        !renderer.GetComponent<TMP_Text>() && !renderers.Contains(renderer))
                        renderers.Add(renderer);
            // Authored boards can be static meshes with separate electrical endpoints.
            if (layoutFocus && renderers.Count == 0)
                foreach (Renderer renderer in subject.GetComponentsInChildren<Renderer>(false))
                    if (renderer is MeshRenderer or SkinnedMeshRenderer && !renderer.GetComponent<TMP_Text>())
                        renderers.Add(renderer);
            sharp = mode is OmegaAngle.Top or OmegaAngle.Macro or OmegaAngle.Hand or OmegaAngle.Instrument;
            if (depthOfField) depthOfField.active = !sharp;
        }

        public bool TryCutTo(Transform subject, OmegaAngle mode, Transform[] details)
        {
            if (!camera || !directed || !subject) return false;
            var previousSubject = primary;
            var previousAngle = angle;
            var previousSubjects = subjects.ToArray();
            float previousStart = shotBegan;
            Vector3 previousFacing = facing;
            SetFocus(subject, mode, details);
            if (Tick() && ShotReady) return true;
            facing = previousFacing;
            SetFocus(previousSubject, previousAngle, previousSubjects);
            shotBegan = previousStart;
            Tick();
            return false;
        }

        public bool Tick()
        {
            if (!camera) return !directed && !clean;
            if (clean && Time.unscaledTime >= nextPresentationScan)
            {
                HideDiagnostics();
                nextPresentationScan = Time.unscaledTime + .5f;
            }
            if (!directed) return true;
            if (!primary)
            { LastProblem = "The native subject is no longer present."; ShotReady = false; return false; }

            Bounds bounds = default;
            bool hasBounds = false;
            foreach (Transform subject in subjects)
                if (subject && (!layoutFocus || subject != primary))
                {
                    if (!hasBounds) { bounds = new Bounds(subject.position, Vector3.one * .12f); hasBounds = true; }
                    else bounds.Encapsulate(subject.position);
                    if (angle == OmegaAngle.Instrument && subject is RectTransform panel)
                    {
                        panel.GetWorldCorners(panelCorners);
                        foreach (Vector3 corner in panelCorners) bounds.Encapsulate(corner);
                    }
                }
            foreach (Renderer renderer in renderers)
                if (renderer && renderer.enabled && renderer.gameObject.activeInHierarchy && !renderer.forceRenderingOff &&
                    (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0)
                {
                    if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
            if (!hasBounds)
            {
                ShotReady = false;
                LastProblem = "The selected layout has no visible engineering subject.";
                return false;
            }
            SubjectBounds = bounds;
            FillCorners(bounds);

            float progress = Mathf.SmoothStep(0, 1, (Time.realtimeSinceStartup - shotBegan) / 7f);
            var (yaw, pitch, fov, margin) = ShotParameters(progress);
            float dolly = angle switch
            {
                OmegaAngle.Wide => Mathf.Lerp(1.01f, 1.11f, progress),
                OmegaAngle.Hero or OmegaAngle.Left45 or OmegaAngle.Right45 => Mathf.Lerp(1.12f, 1f, progress),
                _ => 1f
            };
            float aspect = captureAspect > 0 ? Mathf.Min(captureAspect, camera.aspect) : camera.aspect;
            float blend = 1 - Mathf.Exp(-4.5f * Mathf.Min(.1f, Time.unscaledDeltaTime));
            obstruction = null;
            int attempts = layoutFocus ? angleOffsets.Length * 3 : angleOffsets.Length;
            for (int i = 0; i < attempts; i++)
            {
                int elevation = i / angleOffsets.Length;
                float trialPitch = (pitch + elevation * (angle == OmegaAngle.Top ? -12 : 14)) * Mathf.Deg2Rad;
                float trialFov = fov + 8 * elevation;
                Vector3 outward = Quaternion.AngleAxis(yaw + angleOffsets[i % angleOffsets.Length], Vector3.up) * facing;
                outward = (outward * Mathf.Cos(trialPitch) + Vector3.up * Mathf.Sin(trialPitch)).normalized;
                Quaternion look = Quaternion.LookRotation(-outward, Vector3.up);
                float distance = FitDistance(bounds.center, look, trialFov, aspect, margin, out float ortho);
                // Leave space around the curved shell outside the animated visor mesh.
                if (faceCloseup) { distance *= 1.22f; ortho *= 1.22f; }
                Vector3 desired = bounds.center + outward * (distance * dolly);
                if (!ClearShot(desired, bounds.center)) continue;
                Vector3 next = framed ? Vector3.Lerp(stagedPosition, desired, blend) : desired;
                bool clear = ClearShot(next, bounds.center) && (!framed || ClearDolly(stagedPosition, next));
                if (!clear)
                {
                    if (!framed || !ClearShot(stagedPosition, bounds.center)) continue;
                    next = stagedPosition;
                }
                camera.transform.SetPositionAndRotation(next, Quaternion.LookRotation(bounds.center - next, Vector3.up));
                stagedPosition = next;
                camera.fieldOfView = trialFov;
                if (camera.orthographic) camera.orthographicSize = ortho;
                framed = true;
                ShotReady = HasMargins(margin);
                if (clean) UpdatePresentation(bounds);
                LastProblem = ShotReady ? null : "Subject is still settling inside the capture margins.";
                return true;
            }
            ShotReady = false;
            LastProblem = "The available camera angles are obstructed" +
                (string.IsNullOrEmpty(obstruction) ? "." : " by " + obstruction + ".");
            return framed;
        }

        (float yaw, float pitch, float fov, float margin) ShotParameters(float progress) => angle switch
        {
            OmegaAngle.Wide => (Mathf.Lerp(26, 14, progress), Mathf.Lerp(32, 25, progress), 53, .105f),
            OmegaAngle.Left45 => (Mathf.Lerp(-43, -35, progress), 16, 43, .075f),
            OmegaAngle.Right45 => (Mathf.Lerp(43, 35, progress), 16, 43, .075f),
            OmegaAngle.Top => (0, 83, 44, .12f),
            OmegaAngle.Low => (14, 11, 48, .12f),
            OmegaAngle.Orbit => (Mathf.Lerp(-24, 24, progress), Mathf.Lerp(14, 19, progress), 44, .085f),
            OmegaAngle.Macro => (0, 11, 39, .12f),
            OmegaAngle.Hand => (22, 49, 47, .105f),
            OmegaAngle.Instrument => (0, 6, 38, .095f),
            OmegaAngle.OverShoulder => (145, 29, 48, .13f),
            _ => (Mathf.Lerp(19, 8, progress), Mathf.Lerp(10, 14, progress), 43, .075f)
        };

        void FillCorners(Bounds b)
        {
            for (int i = 0; i < corners.Length; i++)
                corners[i] = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        float FitDistance(Vector3 center, Quaternion rotation, float fov, float aspect, float margin, out float ortho)
        {
            float vertical = Mathf.Tan(fov * Mathf.Deg2Rad * .5f) * (1 - 2 * margin);
            float horizontal = vertical * Mathf.Max(.2f, aspect);
            Quaternion inverse = Quaternion.Inverse(rotation);
            float distance = .35f;
            ortho = .2f;
            foreach (Vector3 corner in corners)
            {
                Vector3 local = inverse * (corner - center);
                float required = Mathf.Max(Mathf.Abs(local.x) / horizontal, Mathf.Abs(local.y) / vertical);
                distance = Mathf.Max(distance, required - local.z + camera.nearClipPlane + .06f);
                ortho = Mathf.Max(ortho, Mathf.Max(Mathf.Abs(local.y), Mathf.Abs(local.x) / Mathf.Max(.2f, aspect)) / (1 - 2 * margin));
            }
            return distance;
        }

        bool HasMargins(float margin)
        {
            float boundary = margin - .025f;
            foreach (Vector3 corner in corners)
            {
                Vector3 p = camera.WorldToViewportPoint(corner);
                if (p.z <= camera.nearClipPlane || p.x < boundary || p.x > 1 - boundary ||
                    p.y < boundary || p.y > 1 - boundary) return false;
            }
            return true;
        }

        bool ClearShot(Vector3 position, Vector3 point)
        {
            if(hero && hero.face && hero.face.display)
            {
                // The physics cast ignores the subject hierarchy, which includes both hands.
                var visor=hero.face.display.bounds;
                Vector3 toFace=visor.center-position;
                var view=new Ray(position,toFace);
                float radius=Mathf.Min(visor.extents.x,visor.extents.y)*.65f;
                bool CoversFace(Transform part)
                {
                    if(!part||!part.gameObject.activeInHierarchy)return false;
                    var delta=part.position-position;
                    float along=Vector3.Dot(delta,view.direction);
                    return along>0 && along<toFace.magnitude && (delta-view.direction*along).sqrMagnitude<radius*radius;
                }
                bool ArmInView(SparkFinalRig.Arm arm)
                {
                    if(arm==null)return false;
                    if(CoversFace(arm.hand)||CoversFace(arm.wristDriver))return true;
                    if(arm.links!=null)foreach(var link in arm.links)if(CoversFace(link))return true;
                    return false;
                }
                if(ArmInView(hero.left)||ArmInView(hero.right)){obstruction="arm across visor";return false;}
            }
            Vector3 ray = point - position;
            if (ray.magnitude < camera.nearClipPlane + .05f) return false;
            int touching = Physics.OverlapSphereNonAlloc(position, .07f, overlaps, mask, QueryTriggerInteraction.Ignore);
            if (touching != 0)
            {
                obstruction = overlaps[0] ? overlaps[0].name : "camera clearance";
                return false;
            }
            // A tabletop can touch the bounds. Stop the sightline just short of its focus.
            float length = Mathf.Max(0,ray.magnitude - .04f);
            int count = Physics.SphereCastNonAlloc(position, .025f, ray.normalized, hits, length, mask, QueryTriggerInteraction.Ignore);
            if (count >= hits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].transform;
                if (!hit || InShotHierarchy(hit)) continue;
                obstruction = hit.name;
                return false;
            }
            return true;
        }

        bool InShotHierarchy(Transform hit)
        {
            foreach (Transform subject in subjects)
                if (subject && (hit == subject || hit.IsChildOf(subject))) return true;
            return false;
        }

        bool ClearDolly(Vector3 from, Vector3 to)
        {
            Vector3 movement = to - from;
            return movement.sqrMagnitude < .00001f ||
                !Physics.SphereCast(from, .055f, movement.normalized, out _, movement.magnitude, mask, QueryTriggerInteraction.Ignore);
        }

        void BeginPresentation()
        {
            presentation = new GameObject("[OMEGA capture lighting]") { hideFlags = HideFlags.HideAndDontSave };
            presentation.transform.SetParent(camera.transform, false);
            camera.allowHDR = true;
            cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData && cameraData.volumeLayerMask.value != 0)
            {
                originalPost = cameraData.renderPostProcessing;
                originalAa = cameraData.antialiasing;
                originalAaQuality = cameraData.antialiasingQuality;
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality = AntialiasingQuality.High;
                for (int layer = 0; layer < 32; layer++)
                    if ((cameraData.volumeLayerMask.value & (1 << layer)) != 0) { presentation.layer = layer; break; }
                var volume = presentation.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 500;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                volume.sharedProfile = profile;
                profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(1.25f); bloom.intensity.Override(.12f);
                var grade = profile.Add<ColorAdjustments>();
                grade.contrast.Override(11f); grade.saturation.Override(-4f);
                profile.Add<Vignette>().intensity.Override(.12f);
                depthOfField = profile.Add<DepthOfField>();
                depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
                depthOfField.gaussianMaxRadius.Override(.85f);
                depthOfField.highQualitySampling.Override(true);
                depthOfField.active = directed && !sharp;
            }
            else cameraData = null;
            if (directed)
            {
                lights[0] = NewLight("Warm key",new Color(1f,.91f,.81f),1.22f);
                lights[1] = NewLight("Cool fill",new Color(.72f,.84f,1f),.54f);
                lights[2] = NewLight("Cyan rim",new Color(.32f,.84f,1f),1.38f);
            }
            HideDiagnostics();
        }

        Light NewLight(string name, Color color, float intensity)
        {
            var part = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            part.transform.SetParent(presentation.transform,false);
            var light = part.AddComponent<Light>();
            light.type=LightType.Spot;light.color=color;light.intensity=intensity;light.spotAngle=52f;
            light.shadows=LightShadows.None;
            return light;
        }

        void UpdatePresentation(Bounds bounds)
        {
            float size=Mathf.Clamp(bounds.extents.magnitude,.25f,4f);
            Transform t=camera.transform;
            for(int i=0;i<lights.Length;i++)
            {
                Light light=lights[i];
                if(!light)continue;
                Vector3 side = i switch
                {
                    0 => -t.right*1.1f+t.up*.95f-t.forward*.8f,
                    1 => t.right*1.15f+t.up*.45f-t.forward*.8f,
                    _ => t.right*.65f+t.up*.72f+t.forward*1.18f
                };
                light.transform.position=bounds.center+side*size;
                light.transform.rotation=Quaternion.LookRotation(bounds.center-light.transform.position,Vector3.up);
                light.range=size*(layoutFocus ? 2.4f : 3.1f);
                light.enabled = !layoutFocus && angle != OmegaAngle.Top;
            }
            if (depthOfField)
            {
                float maxDepth=0;
                foreach(Vector3 corner in corners)
                    maxDepth=Mathf.Max(maxDepth,Vector3.Dot(corner-t.position,t.forward));
                depthOfField.gaussianStart.Override(maxDepth+size*.22f);
                depthOfField.gaussianEnd.Override(maxDepth+size*1.7f);
            }
        }

        void HideDiagnostics()
        {
            foreach(Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if(canvas.enabled && diagnosticCanvases.Contains(canvas.name))
                { hiddenCanvases.Add(canvas);canvas.enabled=false; }
            foreach (RectTransform control in UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None))
            {
                if (!captureControlRoots.Contains(control.name)) continue;
                var group = control.GetComponent<CanvasGroup>();
                if (!group)
                {
                    group = control.gameObject.AddComponent<CanvasGroup>();
                    temporaryControlGroups.Add(group);
                }
                if (!hiddenControls.ContainsKey(group)) hiddenControls.Add(group, group.alpha);
                group.alpha = 0;
            }
            foreach(var diagnostic in UnityEngine.Object.FindObjectsByType<SparkUnifiedEngineeringCoordinator>(FindObjectsSortMode.None))
            {
                var state=new SerializedObject(diagnostic);
                var visible=state.FindProperty("showRuntimeDiagnostics");
                if(visible==null || !visible.boolValue)continue;
                visible.boolValue=false;
                state.ApplyModifiedPropertiesWithoutUndo();
                hiddenDiagnostics.Add(diagnostic);
            }
            if(!directed || !primary) return;
            foreach(TMP_Text label in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
                if(label.enabled && label.name.StartsWith("Text (TMP)",StringComparison.Ordinal) &&
                    label.GetComponentInParent<SparkElectronicObject>() &&
                    !label.GetComponentInParent<SparkMultimeter>() &&
                    !label.GetComponentInParent<SparkMultimeterProbe>() &&
                    !InShotHierarchy(label.transform))
                { hiddenLabels.Add(label); label.enabled=false; }
        }

        public void End()
        {
            if(camera)
            {
                camera.transform.localPosition=originalPosition;
                camera.transform.localRotation=originalRotation;
                camera.fieldOfView=originalFov;
                camera.orthographicSize=originalOrtho;
                camera.allowHDR=originalHdr;
            }
            if(cameraData)
            {
                cameraData.renderPostProcessing=originalPost;
                cameraData.antialiasing=originalAa;
                cameraData.antialiasingQuality=originalAaQuality;
            }
            foreach(Canvas canvas in hiddenCanvases) if(canvas)canvas.enabled=true;
            foreach(TMP_Text label in hiddenLabels) if(label)label.enabled=true;
            foreach (var control in hiddenControls) if (control.Key) control.Key.alpha = control.Value;
            foreach (var group in temporaryControlGroups) if (group) UnityEngine.Object.Destroy(group);
            hiddenControls.Clear();
            temporaryControlGroups.Clear();
            foreach(var diagnostic in hiddenDiagnostics)
            {
                if(!diagnostic)continue;
                var state=new SerializedObject(diagnostic);
                var visible=state.FindProperty("showRuntimeDiagnostics");
                if(visible==null)continue;
                visible.boolValue=true;
                state.ApplyModifiedPropertiesWithoutUndo();
            }
            hiddenDiagnostics.Clear();
            hiddenCanvases.Clear();hiddenLabels.Clear();
            if(presentation) { presentation.SetActive(false);UnityEngine.Object.Destroy(presentation); }
            if(profile)
            {
                foreach(var component in profile.components) if(component)UnityEngine.Object.Destroy(component);
                UnityEngine.Object.Destroy(profile);
            }
            camera=null;primary=null;cameraData=null;presentation=null;profile=null;depthOfField=null;
            Array.Clear(lights,0,lights.Length);
            subjects.Clear();renderers.Clear();
            directed=false;clean=false;framed=false;ShotReady=false;nextPresentationScan=0;
        }
    }
}
#endif
