#if UNITY_EDITOR
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

// The gameplay foundation lives in the predefined Assembly-CSharp assembly.
public sealed class SparkInputTests : InputTestFixture
{
    private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
    private static readonly Type Bench = Type.GetType("ProjectSpark.Gameplay.SparkBenchPointer, Assembly-CSharp", true);
    private static bool Read(string name) => (bool)Bench.GetProperty(name, Static).GetValue(null);
    private static bool KeyState(string name, KeyCode code) =>
        (bool)Bench.GetMethod(name, Static).Invoke(null, new object[] { code });

    [Test]
    public void NoDevicesReturnNeutralState()
    {
        Assert.IsFalse(Read("Pressed"));
        Assert.IsFalse(Read("BackPressed"));
        Assert.IsFalse(KeyState("KeyDown", KeyCode.F8));
        Assert.IsFalse(KeyState("KeyHeld", KeyCode.LeftControl));
    }

    [Test]
    public void SerializedShortcutsKeepTheirEdges()
    {
        var keyboard = InputSystem.AddDevice<Keyboard>();
        Press(keyboard.f8Key);
        Assert.IsTrue(KeyState("KeyDown", KeyCode.F8));
        Assert.IsTrue(KeyState("KeyHeld", KeyCode.F8));
        Release(keyboard.f8Key);
        Assert.IsTrue(KeyState("KeyUp", KeyCode.F8));
        Press(keyboard.digit1Key);
        Assert.IsTrue(KeyState("KeyDown", KeyCode.Alpha1));
        Press(keyboard.escapeKey);
        Assert.IsTrue(Read("BackPressed"));
    }

    [Test]
    public void MouseClickAndReleaseUseOnePointer()
    {
        var mouse = InputSystem.AddDevice<Mouse>();
        Press(mouse.leftButton);
        Assert.IsTrue(Read("Pressed"));
        Assert.IsTrue(KeyState("KeyDown", KeyCode.Mouse0));
        Release(mouse.leftButton);
        Assert.IsTrue(Read("Released"));
        Press(mouse.rightButton);
        Assert.IsTrue(Read("SecondaryPressed"));
    }

    [Test]
    public void TouchWithoutKeyboardOrMouse()
    {
        var screen = InputSystem.AddDevice<Touchscreen>();
        var position = new Vector2(80, 70);
        BeginTouch(1, position, screen: screen);
        Assert.IsTrue(Read("Pressed"));
        Assert.AreEqual(position, (Vector2)(Vector3)Bench.GetProperty("Position", Static).GetValue(null));
        EndTouch(1, position, screen: screen);
        Assert.IsTrue(Read("Released"));
    }

    [Test]
    public void ControllerBackDoesNotSynthesizeKeyboardInput()
    {
        var pad = InputSystem.AddDevice<Gamepad>();
        Press(pad.buttonEast);
        Assert.IsTrue(Read("BackPressed"));
        Assert.IsFalse(KeyState("KeyDown", KeyCode.Escape));
    }
}
#endif
