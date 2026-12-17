#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkSelectionCameraRayVerification
    {
        internal static async Task VerifyDesktopEvents(SparkSelectionController selection, Action<string> log)
        {
            var events = EventSystem.current;
            var gameplay = Object.FindObjectsByType<SparkGameplayController>(FindObjectsSortMode.None)
                .Single(controller => controller.isActiveAndEnabled);
            using var properties = new SerializedObject(gameplay);
            var tools = properties.FindProperty("toolController").objectReferenceValue as SparkToolController;
            var previous = selection.SelectedObject;
            var previousCamera = selection.SelectionCamera;
            if (!events || !tools || !previous || !tools.ActiveTool || gameplay.ActiveSession != null)
                throw new InvalidOperationException("The live selection, EventSystem or native Select tool is unavailable.");
            var previousTool = tools.ActiveTool.ToolType;
            var raySource = new GameObject("Selection event test camera");
            var overlay = new GameObject("Selection event test UI", typeof(Canvas), typeof(GraphicRaycaster));
            var image = new GameObject("Pointer target", typeof(Image), typeof(Button));
            Mouse mouse = null;
            var originalInputSettings = InputSystem.settings;
            InputSettings fixtureSettings = null;
            var primary = (properties.FindProperty("primaryAction").objectReferenceValue as InputActionReference)?.action;
            var pointer = (properties.FindProperty("pointerAction").objectReferenceValue as InputActionReference)?.action;
            var previousUiSelection = events.currentSelectedGameObject;
            var results = new List<string>();
            int actionStarted = 0;
            void Started(InputAction.CallbackContext _) => actionStarted++;
            void Observe(SparkResult result) => results.Add(result.Message);
            gameplay.ResultProduced += Observe;
            try
            {
                if (primary == null || pointer == null || !primary.enabled || !pointer.enabled)
                    throw new InvalidOperationException("The live Input System actions are missing or disabled.");
                primary.started += Started;
                fixtureSettings = Object.Instantiate(originalInputSettings);
                fixtureSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                fixtureSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings = fixtureSettings;
                if (!tools.TrySetTool(SparkToolType.Select, out string toolIssue)) throw new InvalidOperationException(toolIssue);
                var camera = raySource.AddComponent<Camera>();
                camera.rect = new Rect(.25f, .25f, .5f, .5f);
                camera.cullingMask = 0;
                raySource.transform.SetPositionAndRotation(new Vector3(0, 10000, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward));
                selection.SetSelectionCamera(camera);
                var canvas = overlay.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MaxValue;
                image.transform.SetParent(overlay.transform, false);
                overlay.SetActive(false);
                var rect = camera.pixelRect;
                bool Ui(Vector2 point)
                {
                    var hits = new List<RaycastResult>();
                    events.RaycastAll(new PointerEventData(events) { position = point }, hits);
                    return hits.Any(hit => hit.module is GraphicRaycaster);
                }
                Vector2 Find(Func<Vector2, bool> matches)
                {
                    for (int y = 1; y < 9; y++)
                    for (int x = 1; x < 9; x++)
                    {
                        var point = new Vector2(Screen.width * x / 9f, Screen.height * y / 9f);
                        if (matches(point) && !Ui(point)) return point;
                    }
                    throw new InvalidOperationException("No suitable unobstructed input-test point is visible.");
                }
                Vector2 inside = Find(point => rect.Contains(point) &&
                    !Physics.Raycast(camera.ScreenPointToRay(point), Mathf.Infinity, ~0, QueryTriggerInteraction.Ignore));
                Vector2 outside = Find(point => !rect.Contains(point));
                var uiRect = image.GetComponent<RectTransform>();
                uiRect.anchorMin = Vector2.zero;
                uiRect.anchorMax = Vector2.one;
                uiRect.offsetMin = uiRect.offsetMax = Vector2.zero;
                mouse = InputSystem.AddDevice<Mouse>();
                async Task Event(Vector2 point, bool down)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = (ushort)(down ? 1 : 0) });
                    int next = Time.frameCount + 2;
                    float deadline = Time.realtimeSinceStartup + 4;
                    while (Time.frameCount < next && Time.realtimeSinceStartup < deadline) await Task.Delay(15);
                    if (Time.frameCount < next) throw new InvalidOperationException("Input System frames stopped during the click fixture.");
                }
                async Task Click(Vector2 point)
                {
                    await Event(point, false);
                    results.Clear();
                    await Event(point, true);
                    await Event(point, false);
                }

                await Click(inside);
                if (selection.SelectedObject || !results.Any(message => message == "No selectable object."))
                    throw new InvalidOperationException($"The queued desktop mouse press did not clear the empty world ray. " +
                        $"InputAction started={actionStarted}; pointer={pointer.ReadValue<Vector2>()}; event point={inside}; " +
                        $"mouse resolved={primary.controls.Any(control => control.device == mouse)}; focus={Application.isFocused}. " + string.Join(" | ", results));
                log("PASS input event on empty world reached native Select and cleared the previous selection.");
                selection.Select(previous);
                overlay.SetActive(true);
                Canvas.ForceUpdateCanvases();
                await Event(inside, false);
                Canvas.ForceUpdateCanvases();
                if (!Ui(inside)) throw new InvalidOperationException($"The overlay did not receive the graphic ray. " +
                    $"Canvas rect={canvas.pixelRect}; image={uiRect.rect}; draw depth={image.GetComponent<Image>().depth}; position={inside}.");
                events.SetSelectedGameObject(image);
                await Click(inside);
                if (selection.SelectedObject != previous || results.Count != 0 || events.currentSelectedGameObject != image)
                    throw new InvalidOperationException("The UI press leaked to native world selection. " + string.Join(" | ", results));
                log("PASS input event on raycastable UI retained native selection and never published a world result.");
                overlay.SetActive(false);
                await Click(outside);
                if (selection.SelectedObject != previous || !results.Any(message => message.Contains("outside the active selection camera")))
                    throw new InvalidOperationException("The queued outside-viewport press did not hit the selection guard. " + string.Join(" | ", results));
                log("PASS input event outside selection camera bounds reached the native guard and retained selection.");
            }
            finally
            {
                gameplay.ResultProduced -= Observe;
                if (primary != null) primary.started -= Started;
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                selection.SetSelectionCamera(previousCamera);
                selection.Select(previous);
                tools.TrySetTool(previousTool, out _);
                overlay.SetActive(false);
                if (events) events.SetSelectedGameObject(previousUiSelection);
                if (fixtureSettings)
                {
                    InputSystem.settings = originalInputSettings;
                    Object.Destroy(fixtureSettings);
                }
                Object.Destroy(overlay);
                Object.Destroy(raySource);
            }
        }

        internal static void Verify(SparkSelectionController selection, Action<string> log)
        {
            if (!Application.isPlaying || !selection || !selection.SelectedObject)
                throw new InvalidOperationException("Selection ray verification needs a live native selection.");

            Camera previousCamera = selection.SelectionCamera;
            SparkSelectable previousSelection = selection.SelectedObject;
            var cameraObject = new GameObject("Selection ray verification camera");
            try
            {
                // Point away from the workshop so both rays are deterministic physics misses.
                cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 10000f, 0f),
                    Quaternion.LookRotation(Vector3.up, Vector3.forward));
                var camera = cameraObject.AddComponent<Camera>();
                camera.cullingMask = 0;
                camera.rect = new Rect(.25f, .25f, .5f, .5f);
                selection.SetSelectionCamera(camera);

                Rect viewport = camera.pixelRect;
                Vector2 emptyPoint = viewport.center;
                var outsidePoint = new Vector2(viewport.xMin - viewport.width * .25f, viewport.center.y);
                if (!viewport.Contains(emptyPoint) || viewport.Contains(outsidePoint) ||
                    !new Rect(0f, 0f, Screen.width, Screen.height).Contains(outsidePoint) ||
                    Physics.Raycast(camera.ScreenPointToRay(emptyPoint), Mathf.Infinity, ~0, QueryTriggerInteraction.Ignore) ||
                    Physics.Raycast(camera.ScreenPointToRay(outsidePoint), Mathf.Infinity, ~0, QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("Selection ray fixture could not establish two unobstructed points on either side of the camera viewport.");

                if (selection.TrySelect(emptyPoint, out _) || selection.SelectedObject)
                    throw new InvalidOperationException("A valid empty-world ray should clear native selection.");
                log("PASS A valid empty-world ray cleared native selection.");

                selection.Select(previousSelection);
                if (selection.TrySelect(outsidePoint, out string reason) || selection.SelectedObject != previousSelection)
                    throw new InvalidOperationException($"A press outside the camera viewport should retain native selection. Selection result: {reason}");
                log("PASS A press outside the camera viewport preserved native selection.");
            }
            finally
            {
                selection.SetSelectionCamera(previousCamera);
                selection.Select(previousSelection);
                cameraObject.SetActive(false);
                Object.Destroy(cameraObject);
            }
        }
    }
}
#endif
