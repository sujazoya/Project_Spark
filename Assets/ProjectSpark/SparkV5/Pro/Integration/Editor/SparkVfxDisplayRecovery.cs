using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.VFX;
using Object = UnityEngine.Object;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static class SparkVfxDisplayRecovery
    {
        private const string Folder = "Assets/My_Assets/_Project_Spark/VFX Graph/VFX/sci-fi-TEXTURE/";
        private const string Models = "Assets/ProjectSpark/ProGameRoomKit/Models/";
        private const string Materials = "Assets/ProjectSpark/RoomStudio/GeneratedMaterials/";
        private const string Evidence = "Reports/SmartBuild_V3/Final_Certification/";
        private const string Display = Folder + "Spark VFX Display.prefab";
        private const string Showcase = Folder + "sci-fi-TEXTURE.prefab";
        private const string Artwork = "Assets/My_Assets/_Project_Spark/Computer Screen/blank-panel.png";

        internal static void CreateModel()
        {
            if (File.Exists(Display)) throw new IOException("Display recovery prefab already exists.");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Spark VFX Display");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                var authored = new GameObject("Authored screen and housing").transform;
                authored.SetParent(root.transform, false);
                AddModel("13_PS_Studio_MissionPlanningDisplayHousing.fbx", authored);
                AddModel("14_PS_Studio_MissionPlanningDisplayScreen.fbx", authored);
                Renderer[] renderers = authored.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidDataException("No authored display meshes were imported.");
                var bounds = renderers.Select(renderer => renderer.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                if (bounds.size.x <= bounds.size.z || bounds.size.y <= bounds.size.z || bounds.size.y <= 0f)
                    throw new InvalidDataException($"The authored display is not oriented in the expected XY plane: {bounds}.");
                // Retain the original rotation override on the TV root while orienting the imported display
                // to face the same camera as the two existing XY effects.
                var placement = new Quaternion(-0.49991274f, -0.50008726f, -0.49991274f, 0.50008726f);
                var facing = Quaternion.Inverse(placement);
                float scale = 1.1f / bounds.size.y;
                authored.localRotation = facing;
                authored.localScale = Vector3.one * scale;
                authored.localPosition = -(facing * (bounds.center * scale));
                var saved = PrefabUtility.SaveAsPrefabAsset(root, Display);
                if (!saved || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(saved, out string guid, out long rootId) ||
                    !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(saved.transform, out _, out long transformId))
                    throw new InvalidDataException("Unity did not expose the new prefab's root and transform IDs.");
                var image = AssetDatabase.LoadAssetAtPath<Texture2D>(Artwork);
                if (!image || image.width < 1024 || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(image, out string textureGuid, out long textureId))
                    throw new InvalidDataException("The original Project Spark panel art could not be resolved.");
                File.WriteAllText(Evidence + "VFX_Display_Identity.txt",
                    $"{guid}\n{rootId}\n{transformId}\n{textureGuid}\n{textureId}\n{bounds}\nScreen art: {image.width}x{image.height}\n");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AddModel(string filename, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Models + filename);
            var instance = source ? PrefabUtility.InstantiatePrefab(source, parent) as GameObject : null;
            if (!instance) throw new InvalidDataException("Could not load authored display model " + filename);
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                    (filter.sharedMesh.GetVertexAttributes().All(attribute => attribute.attribute != UnityEngine.Rendering.VertexAttribute.TexCoord0)))
                    throw new InvalidDataException("Authored display mesh or UV0 is missing: " + renderer.name);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(imported =>
                {
                    var authored = imported ? AssetDatabase.LoadAssetAtPath<Material>(Materials + imported.name + ".mat") : null;
                    return authored ? authored : throw new InvalidDataException("Missing authored URP material " + imported?.name);
                }).ToArray();
            }
        }

        internal static void VerifyAndCapture()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Showcase);
            if (!asset) throw new InvalidDataException("VFX prefab could not be loaded.");
            var root = asset.transform.Find("TV");
            if (!root || PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root.gameObject) != Display)
                throw new InvalidDataException("The renamed authored TV instance did not resolve.");
            var effects = asset.GetComponentsInChildren<VisualEffect>();
            if (effects.Length != 2 || effects.Any(effect => !effect.visualEffectAsset || !effect.enabled ||
                effect.initialEventName != "OnPlay") || effects.Select(effect => effect.visualEffectAsset.name).Distinct().Count() != 2)
                throw new InvalidDataException("The two original VFX Graph components are not intact.");
            var maps = AssetDatabase.GetDependencies(Folder + "sci-fi-TEXTURE.vfx", true);
            if (!maps.Contains(Artwork))
                throw new InvalidDataException("VFX Graph has not imported the authored screen texture binding.");
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length < 2 || renderers.Any(renderer => renderer.sharedMaterials.Any(material => !material || !material.shader.isSupported)))
                throw new InvalidDataException("The display has missing geometry or unsupported materials.");
            var snapshot = new PreviewRenderUtility();
            try
            {
                var instance = Object.Instantiate(asset);
                snapshot.AddSingleGO(instance);
                snapshot.camera.clearFlags = CameraClearFlags.SolidColor;
                snapshot.camera.backgroundColor = new Color(0.015f, 0.024f, 0.038f);
                snapshot.camera.fieldOfView = 30f;
                snapshot.camera.transform.position = new Vector3(2.8f, 3.1f, -6.8f);
                snapshot.camera.transform.LookAt(new Vector3(-0.55f, 2f, 0.25f));
                snapshot.lights[0].intensity = 1.6f;
                snapshot.lights[0].transform.rotation = Quaternion.Euler(35f, 135f, 0f);
                snapshot.lights[1].intensity = 0.9f;
                foreach (var effect in instance.GetComponentsInChildren<VisualEffect>())
                {
                    effect.Reinit();
                    effect.Play();
                    effect.Simulate(1f / 60f, 60);
                }
                snapshot.BeginPreview(new Rect(0, 0, 1000, 640), GUIStyle.none);
                snapshot.Render(true);
                var render = snapshot.EndPreview() as RenderTexture;
                if (!render) throw new InvalidDataException("No render produced by Unity.");
                var active = RenderTexture.active;
                var image = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = render;
                    image.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0);
                    image.Apply();
                    if (image.GetPixels32().Select(pixel => (pixel.r, pixel.g, pixel.b)).Distinct().Count() < 100)
                        throw new InvalidDataException("VFX display preview contains insufficient rendered detail.");
                    File.WriteAllBytes(Evidence + "VFX_Display_Unity.png", image.EncodeToPNG());
                }
                finally { RenderTexture.active = active; Object.DestroyImmediate(image); }
            }
            finally { snapshot.Cleanup(); }
            File.WriteAllLines(Evidence + "VFX_Display_Verification.txt", new[] {
                "Unity " + Application.unityVersion,
                "PASS TV resolves the authored housing and screen with their original mesh UVs and project URP materials.",
                "PASS Both original enabled VFX Graphs have the original OnPlay bindings.",
                "PASS Sci-fi texture graph imports the replacement screen artwork.",
                "PASS Unity rendered VFX_Display_Unity.png."
            });
        }
    }
}
