#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.VFX;

public sealed class SparkPreBuildVfxTests
{
    const string Path = "Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/sci-fi-TEXTURE.prefab";

    [UnityTest]
    public IEnumerator RepairedDisplayPlaysBothOriginalGraphs()
    {
        Assert.That(Application.companyName, Is.EqualTo("Project Spark Sentinel QA"));
        Assert.That(Application.isPlaying, Is.True);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        Assert.That(prefab, Is.Not.Null);
        var instance = Object.Instantiate(prefab);
        var cameraObject = new GameObject("TV Play Mode verification camera", typeof(Camera));
        var target = new RenderTexture(640, 400, 24);
        target.Create();
        try
        {
            var camera = cameraObject.GetComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(.25f, 2.25f, -5f), Quaternion.LookRotation(new Vector3(-.25f, -.25f, 5.61f)));
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f, .12f, .16f);
            camera.targetTexture = target;
            camera.orthographic = true;
            camera.orthographicSize = 1.8f;
            var tv = instance.transform.Find("TV");
            Assert.That(tv, Is.Not.Null);
            var filters = tv.GetComponentsInChildren<MeshFilter>();
            Assert.That(filters.Length, Is.EqualTo(3));
            Assert.That(filters.All(filter => filter.sharedMesh), Is.True);
            var effects = instance.GetComponentsInChildren<VisualEffect>();
            Assert.That(effects.Length, Is.EqualTo(2));
            Assert.That(effects.All(effect => effect.enabled && effect.visualEffectAsset), Is.True);
            Assert.That(effects.Select(effect => effect.visualEffectAsset.name), Is.EquivalentTo(new[] { "sci-fi-TEXTURE", "sci-fi-lINE" }).IgnoreCase);

            var maxima = new int[effects.Length];
            float end = Time.realtimeSinceStartup + 8;
            int frames = 0;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frames++;
                for (int i = 0; i < effects.Length; i++)
                    maxima[i] = Mathf.Max(maxima[i], effects[i].aliveParticleCount);
                if (frames >= 15 && maxima.All(count => count > 0)) break;
            }
            var log = new List<string>
            {
                $"Graphics {SystemInfo.graphicsDeviceType}, compute {SystemInfo.supportsComputeShaders}, render pipeline {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline}, frames {frames}"
            };
            for (int i = 0; i < effects.Length; i++)
            {
                var effect = effects[i];
                var names = new List<string>();
                effect.GetParticleSystemNames(names);
                log.Add($"{effect.name}: live-particle peak {maxima[i]}, culled {effect.culled}, pipeline target {camera.targetTexture.IsCreated()}");
                foreach (var name in names)
                {
                    var system = effect.GetParticleSystemInfo(name);
                    log.Add($"  {name}: alive {system.aliveCount}, sleeping {system.sleeping}, bounds {system.bounds}");
                }
            }

            var args = System.Environment.GetCommandLineArgs();
            var output = args[System.Array.IndexOf(args, "-sparkPreBuildEvidence") + 1];
            File.WriteAllLines(System.IO.Path.Combine(output, "TV_PlayMode_Observations.txt"), log);
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(System.IO.Path.Combine(output, "TV_PlayMode.png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(image);
            }

            Assert.That(maxima.All(count => count > 0), Is.True, string.Join("\n", log));
        }
        finally
        {
            target.Release();
            Object.Destroy(target);
            Object.Destroy(cameraObject);
            Object.Destroy(instance);
        }
    }
}
#endif
