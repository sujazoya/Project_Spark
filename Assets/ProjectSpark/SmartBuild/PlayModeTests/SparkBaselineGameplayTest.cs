#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class SparkBaselineGameplayTest
{
    [UnityTest]
    public IEnumerator LevelOneCircuitIsIsolatedAndReversible()
    {
        var host = new GameObject("Bootstrap circuit verification");
        try
        {
            // Match the tagged camera in the actual Bootstrap scene.
            var camera = new GameObject("Main Camera", typeof(Camera));
            camera.transform.SetParent(host.transform);
            camera.tag = "MainCamera";
            var type = Type.GetType("ProjectSpark.Bootstrap.Bootstrap, Assembly-CSharp", true);
            var boot = (MonoBehaviour)host.AddComponent(type);
            boot.enabled = false; // Never load the player's MainMenu or progression.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetMethod("BindLoop", flags).Invoke(boot, null);
            var routine = (IEnumerator)type.GetMethod("RunCircuit", flags).Invoke(boot, null);
            while (routine.MoveNext()) yield return routine.Current;
        }
        finally { UnityEngine.Object.Destroy(host); }
    }
}
#endif
