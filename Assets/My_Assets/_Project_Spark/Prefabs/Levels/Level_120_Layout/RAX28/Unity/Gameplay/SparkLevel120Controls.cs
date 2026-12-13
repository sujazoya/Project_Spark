using System;
using ProjectSpark.Cameras;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.HolographicViewer;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UnifiedEngineering;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectSpark.Gameplay.AxisForge
{
    public sealed partial class SparkLevel120Process
    {
        private const float CurrentScale = 1.2f, TrackingScale = 3.2f;
        private static readonly Color Accent = new(.43f, .86f, .92f);
        private static readonly Color Amber = new(1f, .71f, .33f);
        private static readonly Color Ink = new(.018f, .038f, .056f, .985f);
        private Text progressText, instructionText, statusText, railText, faultText, hintText;
        private Image progressFill;
        private SparkLevel120TrainingPlot scope;
        private SparkLevel120PosePlot posePlot;
        private Text axisCaption;
        private readonly Image[] axisTabs = new Image[6];
        private GameObject faultControls, safetyControls;
        private GameObject assemblyControls, copperControls, diagnosticControls;
        private GameObject boardConsole;
        private Canvas boardOverlay;
        private Rect boardSafeArea;
        private Vector2Int boardScreenSize;
        private float boardScale;
        private SparkEngineeringControlPanel engineeringPanel;
        private SparkEngineeringMissionAdvisorPanel missionPanel;
        private SparkUnifiedEngineeringCoordinator engineeringStatus;
        private Button resumeButton;
        private Camera boardCamera;
        private CinemachineBrain brain;
        private SparkGameCameraRig rig;
        private HolographicViewerCamera legacy;
        private PhysicsRaycaster addedRaycaster;
        private MaterialPropertyBlock lampBlock;
        private SparkTutorialCircuitAwareness generalCoach;
        private bool viewOwned, brainEnabled, rigEnabled, legacyEnabled, oldOrtho, focused, routingView, showCopper = true;
        private float oldSize, oldNearClip;
        private Vector3 oldPosition;
        private Quaternion oldRotation;
        private Bounds boardBounds;
        private bool angled;

        private static Bounds BoundsOf(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            Bounds result = renderers[0].bounds;
            foreach (var renderer in renderers) result.Encapsulate(renderer.bounds);
            return result;
        }

        private void FitTable()
        {
            boardBounds = BoundsOf(boardArt);
            var table = GameObject.Find("PS_PRO_GAME_ROOM")?.transform.Find("_PS_ROOM_WALKABLE_COLLIDERS/CentralTable");
            if (!table || !table.TryGetComponent<BoxCollider>(out var surface)) return;
            float lift = fixture.position.y - boardBounds.min.y;
            var top = table.TransformPoint(surface.center + Vector3.up * surface.size.y * .5f);
            fixture.SetPositionAndRotation(top + Vector3.up * (lift + .022f), Quaternion.LookRotation(table.forward, Vector3.up));
            boardBounds = BoundsOf(boardArt);
            fixture.position += Vector3.ProjectOnPlane(top - boardBounds.center, Vector3.up);
            boardBounds = BoundsOf(boardArt);
        }

        private void TakeView()
        {
            if (!boardCamera) return;
            brain = boardCamera.GetComponent<CinemachineBrain>();
            rig = boardCamera.GetComponent<SparkGameCameraRig>();
            legacy = boardCamera.GetComponent<HolographicViewerCamera>();
            oldPosition = boardCamera.transform.position;
            oldRotation = boardCamera.transform.rotation;
            oldOrtho = boardCamera.orthographic;
            oldSize = boardCamera.orthographicSize;
            oldNearClip = boardCamera.nearClipPlane;
            if (rig) { rigEnabled = rig.enabled; rig.enabled = false; }
            if (brain) { brainEnabled = brain.enabled; brain.enabled = false; }
            if (legacy) { legacyEnabled = legacy.enabled; legacy.enabled = false; }
            if (!boardCamera.GetComponent<PhysicsRaycaster>())
            {
                addedRaycaster = boardCamera.gameObject.AddComponent<PhysicsRaycaster>();
                addedRaycaster.eventMask = LayerMask.GetMask("UI");
            }
            viewOwned = true;
        }

        private void RestoreView()
        {
            ReleaseBoardConsole();
            if (generalCoach) generalCoach.enabled = true;
            if (addedRaycaster) Destroy(addedRaycaster);
            if (!viewOwned || !boardCamera) return;
            if (brain) brain.enabled = brainEnabled;
            if (rig) rig.enabled = rigEnabled;
            if (legacy) legacy.enabled = legacyEnabled;
            boardCamera.transform.SetPositionAndRotation(oldPosition, oldRotation);
            boardCamera.orthographic = oldOrtho;
            boardCamera.orthographicSize = oldSize;
            boardCamera.nearClipPlane = oldNearClip;
            viewOwned = false;
        }

        private void ClaimBoardConsole()
        {
            engineeringPanel = FindFirstObjectByType<SparkEngineeringControlPanel>();
            missionPanel = FindFirstObjectByType<SparkEngineeringMissionAdvisorPanel>();
            engineeringStatus = FindFirstObjectByType<SparkUnifiedEngineeringCoordinator>();
            if (engineeringPanel)
            {
                engineeringPanel.SetBoardWorkspace(true);
                engineeringPanel.VisibilityChanged += EngineeringVisibilityChanged;
            }
            if (missionPanel)
            {
                missionPanel.SetBoardWorkspace(true);
                missionPanel.VisibilityChanged += MissionVisibilityChanged;
            }
            if (engineeringStatus) engineeringStatus.BoardWorkspaceActive = true;
        }

        private void ReleaseBoardConsole()
        {
            Canvas.preWillRenderCanvases -= PositionBoardConsole;
            if (engineeringPanel)
            {
                engineeringPanel.VisibilityChanged -= EngineeringVisibilityChanged;
                engineeringPanel.SetBoardWorkspace(false);
                engineeringPanel = null;
            }
            if (missionPanel)
            {
                missionPanel.VisibilityChanged -= MissionVisibilityChanged;
                missionPanel.SetBoardWorkspace(false);
                missionPanel = null;
            }
            if (engineeringStatus) engineeringStatus.BoardWorkspaceActive = false;
            if (boardConsole) boardConsole.SetActive(false);
        }

        private void PositionBoardConsole()
        {
            if (!boardConsole || !boardOverlay || boardOverlay.scaleFactor <= 0f) return;
            var safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            float scale = boardOverlay.scaleFactor;
            if (screen == boardScreenSize && safe == boardSafeArea && Mathf.Approximately(scale, boardScale)) return;
            boardScreenSize = screen;
            boardSafeArea = safe;
            boardScale = scale;
            var console = (RectTransform)boardConsole.transform;
            console.anchoredPosition = new Vector2(20 + safe.xMin / scale, -128 - (screen.y - safe.yMax) / scale);
            float heightFit = (safe.height / scale - 136) / console.rect.height;
            float widthFit = (safe.width / scale - 40) / console.rect.width;
            console.localScale = Vector3.one * Mathf.Clamp(Mathf.Min(heightFit, widthFit), .1f, 1f);
        }

        private void EngineeringVisibilityChanged(bool open)
        {
            if (open && missionPanel) missionPanel.SetExpanded(false);
            RefreshConsoleOwnership();
        }

        private void MissionVisibilityChanged(bool open)
        {
            if (open && engineeringPanel) engineeringPanel.SetExpanded(false);
            RefreshConsoleOwnership();
        }

        private void RefreshConsoleOwnership()
        {
            if (boardConsole) boardConsole.SetActive(
                !(engineeringPanel && engineeringPanel.IsExpanded) && !(missionPanel && missionPanel.IsExpanded));
        }

        public void BoardView()
        {
            angled = false;
            FrameBoard(stage == 1);
        }

        private void AngleView()
        {
            angled = true;
            FrameBoard(false);
        }

        private void FrameBoard(bool showLayers)
        {
            focused = false;
            routingView = showLayers;
            RefreshCopper();
            RefreshPanel();
            if (!viewOwned) return;
            float size = Mathf.Max(boardBounds.size.z / 1.67f,
                boardBounds.size.x / (1.24f * boardCamera.aspect));
            PlaceCamera(boardBounds.center, size);
        }

        public void PadView()
        {
            focused = routingView = true;
            if (!viewOwned) return;
            angled = false;
            Vector3 a = Selected.from.transform.position, b = Selected.to.transform.position;
            PlaceCamera((a + b) * .5f, Mathf.Max(.72f, Vector3.Distance(a, b) * .82f));
        }

        public void FocusPart()
        {
            focused = false;
            angled = false;
            if (viewOwned) PlaceCamera(parts[footprint].footprint.position, 1.15f);
        }

        private void PlaceCamera(Vector3 point, float size)
        {
            var target = point - fixture.right * (size * boardCamera.aspect * .235f);
            boardCamera.orthographic = true;
            boardCamera.orthographicSize = size;
            Vector3 offset = Vector3.up * 6f - fixture.forward * (angled ? 3.4f : 0f);
            Vector3 forward = -offset.normalized;
            Vector3 axisDepth = new(Mathf.Abs(forward.x), Mathf.Abs(forward.y), Mathf.Abs(forward.z));
            // Clip the near chair in the angled view while keeping the whole PCB in front of the camera.
            boardCamera.nearClipPlane = angled
                ? Mathf.Max(oldNearClip, offset.magnitude - Vector3.Dot(boardBounds.extents, axisDepth) - .47f)
                : oldNearClip;
            boardCamera.transform.SetPositionAndRotation(target + offset,
                Quaternion.LookRotation(forward, fixture.forward));
        }

        private void SelectWireTool()
        {
            var ctrl = FindFirstObjectByType<SparkGameplayController>();
            if (!ctrl || !ctrl.ToolController.TrySetTool(SparkToolType.Wire, out _))
            { Reject("The native Wire tool could not be activated."); return; }
            PadView();
            message = "Drag between the two highlighted contacts.";
        }

        private void BuildControls()
        {
            TakeView();
            generalCoach = FindFirstObjectByType<SparkTutorialCircuitAwareness>();
            if (generalCoach && generalCoach.enabled) generalCoach.enabled = false;
            else generalCoach = null;
            var overlay = new GameObject("RAX-28 service console", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            overlay.transform.SetParent(transform, false);
            var canvas = boardOverlay = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 47;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 960);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var console = Panel((RectTransform)overlay.transform, "Axis Forge workspace", 20, 128, 370, 823, Color.clear);
            boardConsole = console.gameObject;
            var panel = Panel(console, "Service console", 0, 0, 370, 663, Ink);
            panel.GetComponent<Image>().raycastTarget = true;
            Panel(panel, "Accent", 0, 0, 370, 3, Accent);
            Label(panel, "THE AXIS FORGE", 15, 13, 340, 38, 27, Color.white);
            Label(panel, "LEVEL 120  /  RAX28-EDU-1  /  TRAINING CIRCUIT", 16, 49, 339, 19, 13, Accent);
            progressText = Label(panel, "", 16, 75, 340, 48, 14, Color.white);
            Panel(panel, "Progress track", 16, 124, 338, 4, new Color(.12f, .22f, .27f));
            progressFill = Panel(panel, "Objective progress", 16, 124, 338, 4, Accent).GetComponent<Image>();
            progressFill.type = Image.Type.Filled;

            statusText = Label(panel, "", 16, 141, 340, 24, 16, Accent);
            instructionText = Label(panel, "", 16, 172, 337, 80, 15, Color.white);
            var diagnosis = Panel(panel, "Live measurements", 12, 256, 346, 124, new Color(.037f, .082f, .104f));
            railText = Label(diagnosis, "", 9, 8, 328, 54, 14, Accent);
            faultText = Label(diagnosis, "", 9, 52, 326, 43, 13, Color.white);
            for (int i = 0; i < axisTabs.Length; i++)
            {
                int axis = i;
                var tab = Panel(diagnosis, $"Axis {(char)('A' + i)}", 9 + i * 55f, 98, 50, 20, Ink);
                var image = axisTabs[i] = tab.GetComponent<Image>();
                image.raycastTarget = true;
                var button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => SelectAxis(axis));
                var label = Label(tab, ((char)('A' + i)).ToString(), 0, 0, 50, 20, 13, Color.white);
                label.alignment = TextAnchor.MiddleCenter;
            }

            assemblyControls = Buttons(panel, "Assembly", new (string, Action)[]
            {
                ("Previous target", () => SelectFootprint((footprint + PartCount - 1) % PartCount)),
                ("Next target", () => SelectFootprint((footprint + 1) % PartCount)),
                ("Matching part", () => SelectPart(footprint)),
                ("Previous part", () => SelectPart((selectedPart + PartCount - 1) % PartCount)),
                ("Next part", () => SelectPart((selectedPart + 1) % PartCount)),
                ("Rotate 90°", RotatePart),
                ("Fit part", () => FitPart()), ("Inspect contacts", () => InspectContacts()), ("Secure part", () => Solder()),
                ("Focus part", FocusPart), ("Board view", BoardView), ("Resume", () => Resume())
            });
            resumeButton = assemblyControls.transform.Find("Resume").GetComponent<Button>();
            copperControls = Buttons(panel, "Copper", new (string, Action)[]
            {
                ("Previous route", () => SelectRoute((selectedRoute + RouteCount) % (RouteCount + 1))),
                ("Next route", () => SelectRoute((selectedRoute + 1) % (RouteCount + 1))),
                ("Change layer", () => SetLayer(layer % LayerCount + 1)),
                ("Plate via", () => PlateVia()), ("Connect pads", () => ConnectPads()), ("Wire tool", SelectWireTool),
                ("Pad view", PadView), ("Board view", BoardView), ("Remove route", () => RemoveSelectedRoute()),
                ("Copper view", () => { showCopper = !showCopper; RefreshCopper(); }),
                ("Layer reference", ToggleLayerReference)
            });
            diagnosticControls = Buttons(panel, "Six-axis commissioning", new (string, Action)[]
            {
                ("Bench power", () => TogglePower()), ("Precharge", () => BeginPrecharge()), ("Close contactor", () => CloseContactor()),
                ("Prove STO A", () => ProveSto(0)), ("Prove STO B", () => ProveSto(1)), ("Home six axes", () => HomeAxes()),
                ("Check workspace", () => TestEnvelope()), ("Run coordinated path", () => RunTrajectory()), ("Angle view", AngleView),
                ("Next layer", () => { angled = false; showCopper = true; SetLayer(layer % LayerCount + 1); FrameBoard(true); }),
                ("Layer reference", ToggleLayerReference), ("Board overview", BoardView)
            });
            faultControls = Buttons(panel, "Axis fault repair", new (string, Action)[]
            {
                ("Fault trial", () => BeginFaultTrial()), ("Probe fault", () => ProbeFault()), ("Apply repair", () => Repair()),
                ("Inspect D via", () => InspectEncoderVia()), ("Select spare", SelectSpare), ("Focus fault site", FocusPart)
            }, 539);
            safetyControls = Buttons(panel, "U48 independent supervision", new (string, Action)[]
            {
                ("Protected path", () => StartProtectedMotion()), ("Open W353", () => OpenW353()), ("Restore W353", () => RestoreW353()),
                ("Reset U48", () => ResetSafety()), ("W353 pad view", () => { SelectRoute(routes.Length); PadView(); })
            }, 539);
            hintText = Label(panel, "", 16, 611, 338, 52, 13, new Color(.71f, .85f, .90f));
            var scopePanel = Panel(console, "Axis current and workcell", 0, 674, 370, 149, Ink);
            axisCaption = Label(scopePanel, "", 12, 7, 196, 20, 13, Accent);
            Label(scopePanel, "VIRTUAL POSE", 239, 7, 120, 20, 13, Accent);
            scope = Box(scopePanel, "Selected U, V, W current and tracking error", 12, 31, 217, 107)
                .gameObject.AddComponent<SparkLevel120TrainingPlot>();
            scope.raycastTarget = false;
            posePlot = Box(scopePanel, "Measured tool pose", 239, 31, 119, 107).gameObject.AddComponent<SparkLevel120PosePlot>();
            posePlot.raycastTarget = false;
            ClaimBoardConsole();
            Canvas.preWillRenderCanvases += PositionBoardConsole;
        }

        public void SelectAxis(int axis)
        {
            if (axis < 0 || axis >= 6 || selectedAxis == axis) return;
            selectedAxis = axis;
            scope?.ResetTrace();
        }

        private void ToggleLayerReference()
        {
            if (!referenceLayers) return;
            bool show = !referenceLayers.gameObject.activeSelf;
            foreach (Transform child in referenceLayers)
                child.gameObject.SetActive(child.name.Contains($"L{layer:00}_Reference", StringComparison.Ordinal));
            referenceLayers.gameObject.SetActive(show);
        }

        private void RefreshCopper()
        {
            if (!manager) return;
            if (referenceLayers && referenceLayers.gameObject.activeSelf)
                referenceLayers.gameObject.SetActive(false);
            foreach (var route in routes)
            {
                route.copper.enabled = routingView && showCopper && route.layer == layer && HasWire(route);
                if (route.viaVisual)
                    route.viaVisual.enabled = routingView && showCopper && route.barrel.IsClosed &&
                        (route.layer == layer || route.exitLayer == layer);
            }
            jumper.copper.enabled = routingView && linked;
            if (assemblyArt) assemblyArt.SetActive(!routingView);
        }

        private void RefreshPanel()
        {
            if (!progressText) return;
            if (addedRaycaster) addedRaycaster.enabled = stage != 1;
            bool copperAvailable = stage == 1 || stage is >= 2 and <= 5 && !Construction && !powered;
            var route = Selected;
            if (boardConsole.activeInHierarchy) RefreshConsoleReadouts(copperAvailable, route);
            UpdateBoardMarkers(copperAvailable, route);
        }

        private void RefreshConsoleReadouts(bool copperAvailable, Route route)
        {
            assemblyControls.SetActive(stage == 0);
            copperControls.SetActive(copperAvailable);
            diagnosticControls.SetActive(stage >= 2 && !copperAvailable);
            faultControls.SetActive(stage == 4 && diagnosticControls.activeSelf);
            safetyControls.SetActive(stage >= 5 && diagnosticControls.activeSelf);
            if (assemblyControls.activeSelf) resumeButton.interactable = installed == 0 && PlayerPrefs.HasKey(CheckpointKey);
            progressText.text = $"{stage}/6 OBJECTIVES\n{installed}/{PartCount} parts    {routed}/{RouteCount} routes    {plated}/{ViaCount} vias";
            progressFill.rectTransform.sizeDelta = new Vector2(338f * stage / 6f, 4f);
            statusText.text = stage == 0 ? "ASSEMBLY" : copperControls.activeSelf ? "COPPER & VIAS" : benchState;
            statusText.color = activeFault >= 0 && !reworked || interrupted && !safetyReset ? Amber : Accent;

            if (stage == 0)
                instructionText.text = $"Footprint {parts[footprint].label}   /   Tray {parts[selectedPart].label} · {rotation}°\n{message}";
            else if (copperControls.activeSelf)
                instructionText.text = $"{route.id} · {(route.net.StartsWith("CHECK_", StringComparison.Ordinal) ? route.group.Replace('_', ' ') : route.net.Replace('_', ' '))} · L{route.layer:D2}\n" +
                    (route.barrel && !route.barrel.IsClosed ? $"{route.viaId} spans L{route.layer:D2} to L{route.exitLayer:D2}.\n" : "") + message;
            else instructionText.text = message;
            railText.text = $"DC LINK {Bus:F2} V    STO A {(StoA ? "+" : "−")} / B {(StoB ? "+" : "−")}\n" +
                $"AXES {ReadyAxes}/6   W353 {(linked ? Fresh ? "FRESH" : "LINKED" : "OPEN")}   U48 {(Inhibited ? "INHIBITED" : "PERMIT")}";
            var selected = robot.Joints[selectedAxis];
            faultText.text = $"AXIS {(char)('A' + selectedAxis)}   {selected.Position:F1}° / {selected.Target:F1}°   {selected.ObservedTemperature:F1} °C\n" +
                $"ENC {(selected.EncoderPresent ? "LIVE" : "STALE")}    THERMAL {(selected.ThermalPresent ? "LIVE" : "STALE")}    REPAIRS {repaired}/3";
            axisCaption.text = $"{(char)('A' + selectedAxis)}  U/V/W ±{CurrentScale:F1} A  ·  ERR ±{TrackingScale:F1}°";
            posePlot.Present(robot.Actual, robot.Goal.position, TorqueOn);
            for (int axis = 0; axis < axisTabs.Length; axis++)
                axisTabs[axis].color = axis == selectedAxis ? new Color(.16f, .35f, .41f) : new Color(.035f, .11f, .14f);
            hintText.text = copperAvailable ? $"{route.from.name} → {route.to.name}\nGold start / cyan destination" : evidence;
            if (diagnosticControls.activeSelf && routingView && !focused)
                hintText.text = $"Copper layer L{layer:00} of {LayerCount}\n" + hintText.text;
        }

        private void UpdateBoardMarkers(bool copperAvailable, Route route)
        {
            for (int axis = 0; axis < axisTabs.Length; axis++)
            {
                var marker = axisMarkers[axis];
                marker.enabled = powered && !routingView;
                if (!marker.enabled) continue;
                lampBlock ??= new MaterialPropertyBlock();
                var color = drives[axis] && encoders[axis] && thermals[axis] ? axis == selectedAxis ? Accent : new Color(.15f, .43f, .55f) : Color.red;
                lampBlock.SetColor("_BaseColor", color);
                lampBlock.SetColor("_EmissionColor", color * .32f);
                marker.SetPropertyBlock(lampBlock);
            }
            locationMarker.enabled = stage == 0 && installed < PartCount;
            if (locationMarker.enabled) locationMarker.transform.position = parts[footprint].footprint.position + Vector3.up * .17f;
            bool highlight = routingView && layer == route.layer && (copperAvailable || route == jumper);
            startMarker.enabled = endMarker.enabled = highlight;
            if (highlight)
            {
                startMarker.transform.position = route.from.transform.position + Vector3.up * .026f;
                endMarker.transform.position = route.to.transform.position + Vector3.up * .026f;
            }
            for (int i = 0; i < faultOverlays.Length; i++)
            {
                bool visible = activeFault == i && faultWitnessed && !reworked;
                if (faultOverlays[i].activeSelf != visible) faultOverlays[i].SetActive(visible);
            }
            Color glow = !Inhibited ? Accent : activeFault >= 0 && faultWitnessed ? Amber : new Color(.08f, .26f, .32f);
            lampBlock ??= new MaterialPropertyBlock();
            lampBlock.SetColor("_BaseColor", glow);
            lampBlock.SetColor("_EmissionColor", glow * .35f);
            statusLamp.SetPropertyBlock(lampBlock);
        }

        private static GameObject Buttons(RectTransform panel, string name, (string caption, Action action)[] actions, int y = 395)
        {
            var group = Box(panel, name, 13, y, 344, Mathf.CeilToInt(actions.Length / 3f) * 36);
            for (int i = 0; i < actions.Length; i++)
            {
                var action = actions[i];
                var rect = Panel(group, action.caption, i % 3 * 116, i / 3 * 36, 110, 32, new Color(.049f, .194f, .235f));
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = rect.GetComponent<Image>();
                button.targetGraphic.raycastTarget = true;
                button.onClick.AddListener(() => action.action());
                Label(rect, action.caption, 3, 0, 104, 32, 13, Color.white).alignment = TextAnchor.MiddleCenter;
            }
            return group.gameObject;
        }

        private static RectTransform Box(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private static RectTransform Panel(RectTransform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Box(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text Label(RectTransform parent, string value, float x, float y, float w, float h, int size, Color color)
        {
            var label = Box(parent, "Text", x, y, w, h).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = value;
            label.fontSize = size;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = color;
            return label;
        }
    }
}
