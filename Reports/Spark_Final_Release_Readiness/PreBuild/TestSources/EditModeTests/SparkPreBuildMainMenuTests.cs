using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class SparkPreBuildMainMenuTests
{
    const string MainMenu = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";

    [Test]
    public void SavedMainMenuResolvesOriginalSpritesAndAllSerializedReferences()
    {
        var scene = EditorSceneManager.OpenPreviewScene(MainMenu);
        try
        {
            var sprites = new Dictionary<ulong, string>
            {
                { 90786858, "49c9b1a4fcdd74047bd9d68b07ae2473" },
                { 41347195, "06c806b8655f28146b0c241add47a392" },
                { 541517370, "9349f6b29d43db14db5713246dd5e613" },
                { 1369086693, "06c806b8655f28146b0c241add47a392" }
            };
            var missing = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            foreach (var component in node.GetComponents<Component>())
            {
                if (!component || component is Transform) continue;
                if (component is Image image)
                {
                    var id = GlobalObjectId.GetGlobalObjectIdSlow(image).targetObjectId;
                    if (sprites.TryGetValue(id, out string expectedGuid))
                    {
                        Assert.That(image.sprite, Is.Not.Null, node.name);
                        Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(image.sprite, out string guid, out long localId), Is.True);
                        Assert.That(guid, Is.EqualTo(expectedGuid));
                        Assert.That(localId, Is.EqualTo(21300000));
                        sprites.Remove(id);
                    }
                }
                using var serialized = new SerializedObject(component);
                using var property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference &&
                        !property.objectReferenceValue && property.objectReferenceInstanceIDValue != 0)
                        missing.Add(node.name + "/" + component.GetType().Name + "." + property.propertyPath);
                }
            }
            Assert.That(sprites.Keys.ToArray(), Is.Empty, "Every authored sprite owner must be visited.");
            Assert.That(missing, Is.Empty, "Unresolved references in the saved scene.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
}
