using UnityEngine;
using ProjectSpark.ScreenRaySafety;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace ProjectSpark.Gameplay
{
    internal static class SparkBenchPointer
    {
#if UNITY_EDITOR
        private static readonly List<RaycastResult> hits = new();
        private static PointerEventData eventData;
        private static EventSystem eventOwner;
        private static int sampledFrame = -1;
        private static int fingerId;
        private static bool tracking, suppress, startedOverUi;
        private static bool cameraPairTracking, cameraPairBlocked;
        private static bool pressed, held, released, cancelled;
        private static bool pointerHitsUi;
        private static bool hasPosition;
        private static Vector2 position;
        private static Vector2Int viewport;
        private static TouchControl first, second;

        internal static Vector3 Position { get { Sample(); return position; } }
        internal static bool TryGetPosition(out Vector2 point)
        {
            Sample();
            point = position;
            return hasPosition;
        }
        internal static bool Pressed { get { Sample(); return pressed; } }
        internal static bool Held { get { Sample(); return held; } }
        internal static bool Released { get { Sample(); return released; } }
        internal static bool Cancelled { get { Sample(); return cancelled; } }
        internal static bool SecondaryPressed { get { Sample(); return cancelled || (MouseInputAllowed && Mouse.current?.rightButton.wasPressedThisFrame == true); } }
        internal static bool IsOverUI()
        {
            Sample();
            return ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.AnyGestureActive || (usingTouch && startedOverUi) || pointerHitsUi;
        }

        internal static bool TryGetCameraPair(out int firstId, out int secondId, out Vector2 a, out Vector2 b)
        {
            Sample();
            firstId = secondId = 0;
            a = b = default;
            if (!usingTouch || first == null || second == null || cameraPairBlocked) return false;
            a = first.position.ReadValue();
            b = second.position.ReadValue();
            if (!IsTouchWithinDisplay(a) || !IsTouchWithinDisplay(b) || HitsUi(a) || HitsUi(b)) return false;
            firstId = first.touchId.ReadValue();
            secondId = second.touchId.ReadValue();
            return true;
        }

        private static bool HitsUi(Vector2 screenPoint)
        {
            if (!IsTouchWithinDisplay(screenPoint)) return false;
            var camera = Camera.main;
            if (camera && camera.TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig) &&
                rig.IsPointerOverViewControls(screenPoint)) return true;
            var events = EventSystem.current;
            if (!events) return false;
            if (eventOwner != events)
            {
                eventOwner = events;
                eventData = new PointerEventData(events);
            }
            eventData.Reset();
            eventData.position = screenPoint;
            events.RaycastAll(eventData, hits);
            bool blocked = false;
            for (int i = 0; i < hits.Count && !blocked; i++)
                blocked = hits[i].module is GraphicRaycaster;
            hits.Clear();
            return blocked;
        }


        private static bool usingTouch, mouseBlocked, mouseWasHeld, waitForAllUp;
        private static Touchscreen touchOwner;
        internal static bool UsingTouch { get { Sample(); return usingTouch; } }
        internal static bool MouseInputAllowed { get { Sample(); return !usingTouch && !mouseBlocked && !waitForAllUp && hasPosition && Application.isFocused; } }
        internal static float EditorZoomSensitivity { get; private set; } = 1f;
        internal static float EditorPanSensitivity { get; private set; } = 1f;
        internal static float EditorOrbitSensitivity { get; private set; } = 1f;
        private static float ReadSensitivity(string key)
        {
            float value = UnityEditor.EditorPrefs.GetFloat("SARABIX.Spark.AdaptiveInputV2." + key, 1f);
            return float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp(value, .25f, 3f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAdaptiveInput()
        {
            sampledFrame = -1;
            EditorZoomSensitivity = ReadSensitivity("Zoom");
            EditorPanSensitivity = ReadSensitivity("Pan");
            EditorOrbitSensitivity = ReadSensitivity("Orbit");
            fingerId = 0;
            tracking = suppress = startedOverUi = cameraPairTracking = cameraPairBlocked = false;
            pressed = held = released = cancelled = pointerHitsUi = hasPosition = false;
            usingTouch = mouseBlocked = mouseWasHeld = waitForAllUp = false;
            first = second = null; touchOwner = null;
            eventData = null; eventOwner = null; hits.Clear();
            position = default; viewport = default;
        }

        private static void Sample()
        {
            if (sampledFrame == Time.frameCount) return;
            sampledFrame = Time.frameCount;
            var screen = Touchscreen.current;
            var mouse = Mouse.current;
            bool touchDown = false;
            if (screen != null)
                foreach (TouchControl touch in screen.touches)
                    if (touch.press.isPressed) { touchDown = true; break; }
            bool mouseDown = mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
            pressed = held = released = cancelled = pointerHitsUi = hasPosition = false;
            first = second = null;
            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput || !Application.isFocused)
            {
                cancelled = tracking || mouseWasHeld || usingTouch;
                tracking = suppress = startedOverUi = cameraPairTracking = cameraPairBlocked = false;
                usingTouch = touchDown || usingTouch; touchOwner = null;
                waitForAllUp = true; mouseBlocked = true; mouseWasHeld = false;
                return;
            }
            if (waitForAllUp)
            {
                if (touchDown || mouseDown) return;
                waitForAllUp = mouseBlocked = usingTouch = false;
            }
            // Keep the touch release/cancel frame owned by touch. No mouse click can leak through it.
            if (touchDown || tracking || suppress)
            {
                bool switchingFromMouse = !usingTouch && mouseWasHeld;
                usingTouch = true; mouseBlocked = mouseDown; mouseWasHeld = false;
                if (tracking && touchOwner != screen)
                {
                    cancelled = true;
                    tracking = suppress = startedOverUi = cameraPairTracking = cameraPairBlocked = false;
                    touchOwner = null;
                    waitForAllUp = touchDown || mouseDown;
                    return;
                }
                touchOwner = screen;
                if (switchingFromMouse)
                {
                    cancelled = true;
                    // Cancel the previous owner; require a fresh gesture before accepting touch.
                    tracking = suppress = startedOverUi = cameraPairTracking = cameraPairBlocked = false;
                    waitForAllUp = true;
                    return;
                }
                SampleTouch();
                return;
            }
            usingTouch = false; touchOwner = null;
            startedOverUi = false;
            if (mouseBlocked && !mouseDown) mouseBlocked = false;
            if (mouse == null) { cancelled = mouseWasHeld; mouseWasHeld = false; return; }
            var point = mouse.position.ReadValue();
            hasPosition = IsTouchWithinDisplay(point);
            if (hasPosition) { position = point; pointerHitsUi = HitsUi(point); }
            if (!hasPosition && mouseWasHeld) { cancelled = true; mouseBlocked = mouseDown; }
            if (!mouseBlocked && hasPosition)
            {
                pressed = mouse.leftButton.wasPressedThisFrame;
                held = mouse.leftButton.isPressed;
                released = mouse.leftButton.wasReleasedThisFrame;
            }
            mouseWasHeld = !mouseBlocked && held;
        }
        private static void SampleTouch()
        {
            pressed = held = released = cancelled = pointerHitsUi = false;
            hasPosition = false;
            first = second = null;
            TouchControl owned = null;
            int count = 0;
            var screen = Touchscreen.current;
            if (screen != null)
            {
                foreach (TouchControl touch in screen.touches)
                {
                    if (tracking && touch.touchId.ReadValue() == fingerId) owned = touch;
                    if (!touch.press.isPressed) continue;
                    if (count == 0) first = touch;
                    else if (count == 1) second = touch;
                    count++;
                }
            }

            if (ProjectSpark.CircuitGate.SparkCircuitGate.IsBlockingGameplayInput)
            {
                cancelled=tracking;
                tracking=false;
                suppress=count>0;
                return;
            }
            var currentViewport = new Vector2Int(Screen.width, Screen.height);
            if (tracking && currentViewport != viewport && !suppress && !startedOverUi)
            {
                cancelled = true;
                suppress = true;
            }
            viewport = currentViewport;

            if (count == 0)
            {
                if (tracking)
                {
                    hasPosition = owned != null && TrySamplePosition(owned);
                    released = hasPosition && !suppress && !startedOverUi &&
                        owned?.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Ended;
                    cancelled |= !released && !suppress && !startedOverUi;
                }
                tracking = suppress = false;
                cameraPairTracking = cameraPairBlocked = false;
                if (!released && !cancelled) startedOverUi = false;
                if (released) pointerHitsUi = HitsUi(position);
                return;
            }
            if (!tracking && !suppress)
            {
                fingerId = first.touchId.ReadValue();
                if (!TrySamplePosition(first))
                {
                    suppress = true;
                    return;
                }
                startedOverUi = HitsUi(position);
                tracking = true;
                owned = first;
                pressed = count == 1 && !startedOverUi &&
                    first.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began;
                if (!pressed && !startedOverUi && count == 1) suppress = true;
            }
            if (count > 2) cameraPairBlocked = true;
            if (count > 1 || owned == null || !owned.press.isPressed)
            {
                if (count > 1 && !cameraPairTracking)
                {
                    cameraPairTracking = true;
                    cameraPairBlocked = count > 2 || startedOverUi || HitsUi(first.position.ReadValue()) ||
                        HitsUi(second.position.ReadValue());
                }
                cancelled |= !suppress && !startedOverUi;
                suppress = true;
                return;
            }
            hasPosition = TrySamplePosition(owned) && !suppress;
            if (!hasPosition)
            {
                cancelled |= !suppress && !startedOverUi;
                suppress = true;
                return;
            }
            held = !suppress && !startedOverUi;
            if (held) pointerHitsUi = HitsUi(position);
        }

        private static bool TrySamplePosition(TouchControl touch)
        {
            var sample = touch.position.ReadValue();
            if (!IsTouchWithinDisplay(sample)) return false;
            position = sample;
            return true;
        }

        private static bool IsTouchWithinDisplay(Vector2 point) => SparkSafeScreenRay.IsFinite(point) &&
            point.x >= 0f && point.y >= 0f && point.x < Screen.width && point.y < Screen.height;
#elif UNITY_ANDROID && !UNITY_EDITOR
        private static readonly List<RaycastResult> hits = new();
        private static PointerEventData eventData;
        private static EventSystem eventOwner;
        private static int sampledFrame = -1;
        private static int fingerId;
        private static bool tracking, suppress, startedOverUi;
        private static bool cameraPairTracking, cameraPairBlocked;
        private static bool pressed, held, released, cancelled;
        private static bool pointerHitsUi;
        private static bool hasPosition;
        private static Vector2 position;
        private static Vector2Int viewport;
        private static TouchControl first, second;

        internal static Vector3 Position { get { Sample(); return position; } }
        internal static bool TryGetPosition(out Vector2 point)
        {
            Sample();
            point = position;
            return hasPosition;
        }
        internal static bool Pressed { get { Sample(); return pressed; } }
        internal static bool Held { get { Sample(); return held; } }
        internal static bool Released { get { Sample(); return released; } }
        internal static bool Cancelled { get { Sample(); return cancelled; } }
        internal static bool SecondaryPressed => Cancelled;
        internal static bool IsOverUI()
        {
            Sample();
            return ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.AnyGestureActive || startedOverUi || pointerHitsUi;
        }

        internal static bool TryGetCameraPair(out int firstId, out int secondId, out Vector2 a, out Vector2 b)
        {
            Sample();
            firstId = secondId = 0;
            a = b = default;
            if (first == null || second == null || cameraPairBlocked) return false;
            a = first.position.ReadValue();
            b = second.position.ReadValue();
            if (!IsTouchWithinDisplay(a) || !IsTouchWithinDisplay(b) || HitsUi(a) || HitsUi(b)) return false;
            firstId = first.touchId.ReadValue();
            secondId = second.touchId.ReadValue();
            return true;
        }

        private static bool HitsUi(Vector2 screenPoint)
        {
            if (!IsTouchWithinDisplay(screenPoint)) return false;
            var camera = Camera.main;
            if (camera && camera.TryGetComponent<ProjectSpark.Cameras.SparkGameCameraRig>(out var rig) &&
                rig.IsPointerOverViewControls(screenPoint)) return true;
            var events = EventSystem.current;
            if (!events) return false;
            if (eventOwner != events)
            {
                eventOwner = events;
                eventData = new PointerEventData(events);
            }
            eventData.Reset();
            eventData.position = screenPoint;
            events.RaycastAll(eventData, hits);
            bool blocked = false;
            for (int i = 0; i < hits.Count && !blocked; i++)
                blocked = hits[i].module is GraphicRaycaster;
            hits.Clear();
            return blocked;
        }

        private static void Sample()
        {
            if (sampledFrame == Time.frameCount) return;
            sampledFrame = Time.frameCount;
            pressed = held = released = cancelled = pointerHitsUi = false;
            hasPosition = false;
            first = second = null;
            TouchControl owned = null;
            int count = 0;
            var screen = Touchscreen.current;
            if (screen != null)
            {
                foreach (TouchControl touch in screen.touches)
                {
                    if (tracking && touch.touchId.ReadValue() == fingerId) owned = touch;
                    if (!touch.press.isPressed) continue;
                    if (count == 0) first = touch;
                    else if (count == 1) second = touch;
                    count++;
                }
            }

            var currentViewport = new Vector2Int(Screen.width, Screen.height);
            if (tracking && currentViewport != viewport && !suppress && !startedOverUi)
            {
                cancelled = true;
                suppress = true;
            }
            viewport = currentViewport;

            if (count == 0)
            {
                if (tracking)
                {
                    hasPosition = owned != null && TrySamplePosition(owned);
                    released = hasPosition && !suppress && !startedOverUi &&
                        owned?.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Ended;
                    cancelled |= !released && !suppress && !startedOverUi;
                }
                tracking = suppress = false;
                cameraPairTracking = cameraPairBlocked = false;
                if (!released && !cancelled) startedOverUi = false;
                if (released) pointerHitsUi = HitsUi(position);
                return;
            }
            if (!tracking && !suppress)
            {
                fingerId = first.touchId.ReadValue();
                if (!TrySamplePosition(first))
                {
                    suppress = true;
                    return;
                }
                startedOverUi = HitsUi(position);
                tracking = true;
                owned = first;
                pressed = count == 1 && !startedOverUi &&
                    first.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began;
                if (!pressed && !startedOverUi && count == 1) suppress = true;
            }
            if (count > 1 || owned == null || !owned.press.isPressed)
            {
                if (count > 1 && !cameraPairTracking)
                {
                    cameraPairTracking = true;
                    cameraPairBlocked = startedOverUi || HitsUi(first.position.ReadValue()) ||
                        HitsUi(second.position.ReadValue());
                }
                cancelled |= !suppress && !startedOverUi;
                suppress = true;
                return;
            }
            hasPosition = TrySamplePosition(owned) && !suppress;
            if (!hasPosition)
            {
                cancelled |= !suppress && !startedOverUi;
                suppress = true;
                return;
            }
            held = !suppress && !startedOverUi;
            if (held) pointerHitsUi = HitsUi(position);
        }

        private static bool TrySamplePosition(TouchControl touch)
        {
            var sample = touch.position.ReadValue();
            if (!IsTouchWithinDisplay(sample)) return false;
            position = sample;
            return true;
        }

        private static bool IsTouchWithinDisplay(Vector2 point) => SparkSafeScreenRay.IsFinite(point) &&
            point.x >= 0f && point.y >= 0f && point.x < Screen.width && point.y < Screen.height;
#else
        private static Pointer Device => Pointer.current;
        internal static Vector3 Position => TryGetPosition(out var position) ? position : Vector2.zero;
        internal static bool TryGetPosition(out Vector2 point)
        {
            var device = Device;
            point = device != null ? device.position.ReadValue() : default;
            return device != null && SparkSafeScreenRay.IsFinite(point);
        }
        private static readonly List<RaycastResult> desktopHits = new();
        private static EventSystem desktopEventOwner;
        private static PointerEventData desktopEvent;
        internal static bool IsOverUI()
        {
            if(ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.AnyGestureActive)return true;
            var events=EventSystem.current;
            if(!events || !TryGetPosition(out var p))return false;
            if(desktopEventOwner!=events){desktopEventOwner=events;desktopEvent=new PointerEventData(events);}
            desktopEvent.Reset();desktopEvent.position=p;
            events.RaycastAll(desktopEvent,desktopHits);
            bool hit=false;
            for(int i=0;i<desktopHits.Count&&!hit;i++)hit=desktopHits[i].module is GraphicRaycaster;
            desktopHits.Clear();return hit;
        }
        internal static bool Pressed => Device?.press.wasPressedThisFrame == true;
        internal static bool Held => Device?.press.isPressed == true;
        internal static bool Released => Device?.press.wasReleasedThisFrame == true;
        internal static bool Cancelled => false;
        internal static bool SecondaryPressed => Mouse.current?.rightButton.wasPressedThisFrame == true;
#endif
#if UNITY_EDITOR
        internal static float ScrollY => MouseInputAllowed ? (Mouse.current?.scroll.ReadValue().y ?? 0f) / 120f : 0f;
#else
        internal static float ScrollY => (Mouse.current?.scroll.ReadValue().y ?? 0f) / 120f;
#endif
        internal static bool BackPressed => KeyDown(KeyCode.Escape) ||
            Gamepad.current?.buttonEast.wasPressedThisFrame == true;
        internal static bool KeyDown(KeyCode key) => key == KeyCode.Mouse0
            ? Pressed : ResolveKey(key)?.wasPressedThisFrame == true;
        internal static bool KeyHeld(KeyCode key) => key == KeyCode.Mouse0
            ? Held : ResolveKey(key)?.isPressed == true;
        internal static bool KeyUp(KeyCode key) => key == KeyCode.Mouse0
            ? Released : ResolveKey(key)?.wasReleasedThisFrame == true;

        private static ButtonControl ResolveKey(KeyCode code)
        {
            if (code == KeyCode.Mouse1) return Mouse.current?.rightButton;
            if (code == KeyCode.Mouse2) return Mouse.current?.middleButton;
            var keyboard = Keyboard.current;
            if (keyboard == null) return null;
            int value = (int)code;
            if (value >= (int)KeyCode.A && value <= (int)KeyCode.Z)
                return keyboard[Key.A + (value - (int)KeyCode.A)];
            if (value >= (int)KeyCode.F1 && value <= (int)KeyCode.F12)
                return keyboard[Key.F1 + (value - (int)KeyCode.F1)];
            if (value >= (int)KeyCode.Alpha1 && value <= (int)KeyCode.Alpha9)
                return keyboard[Key.Digit1 + (value - (int)KeyCode.Alpha1)];
            Key key = code switch
            {
                KeyCode.Escape => Key.Escape,
                KeyCode.Alpha0 => Key.Digit0,
                KeyCode.Return => Key.Enter,
                KeyCode.KeypadEnter => Key.NumpadEnter,
                KeyCode.Space => Key.Space,
                KeyCode.UpArrow => Key.UpArrow,
                KeyCode.DownArrow => Key.DownArrow,
                KeyCode.LeftArrow => Key.LeftArrow,
                KeyCode.RightArrow => Key.RightArrow,
                KeyCode.Delete => Key.Delete,
                KeyCode.Backspace => Key.Backspace,
                KeyCode.LeftControl => Key.LeftCtrl,
                KeyCode.RightControl => Key.RightCtrl,
                KeyCode.LeftAlt => Key.LeftAlt,
                KeyCode.RightAlt => Key.RightAlt,
                KeyCode.LeftShift => Key.LeftShift,
                KeyCode.RightShift => Key.RightShift,
                _ => Key.None
            };
            return key == Key.None ? null : keyboard[key];
        }
    }
}
