using ProjectSpark.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.AbsoluteV13
{
    public static class SparkV13StagingBindings
    {
        [MenuItem("Project Spark/Global Services/V13/Add staging notice bindings")]
        static void AddStagingBindings()
        {
            if (PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android) != SparkV13RemoteClient.StagingPackage &&
                PlayerSettings.companyName != "Project Spark Sentinel QA")
                throw new System.InvalidOperationException("Use a disposable project or the separate Android staging identity.");

            var surface = Selection.activeGameObject;
            if (!surface || !surface.GetComponentInParent<Canvas>() || surface.scene.name != "MainMenu")
                throw new System.InvalidOperationException("Select the existing MainMenu home surface below its Canvas.");
            if (surface.GetComponentInChildren<SparkV13RemoteClient>(true)) return;

            var holder = new GameObject("Spark V13 Notices", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(holder, "Add Spark V13 staging notices");
            holder.transform.SetParent(surface.transform, false);
            var root = (RectTransform)holder.transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var client = holder.AddComponent<SparkV13RemoteClient>();
            var clientData = new SerializedObject(client);
            clientData.FindProperty("versionCodeOverride").intValue = PlayerSettings.Android.bundleVersionCode;
            clientData.ApplyModifiedPropertiesWithoutUndo();

            var presenter = holder.AddComponent<SparkV13NoticePanel>();
            var dialog = Rect("Notice", root, new Vector2(.18f, .24f), new Vector2(.82f, .76f));
            dialog.gameObject.AddComponent<Image>().color = new Color(.03f,.10f,.16f,.98f);
            var title = Label("Title", dialog, new Vector2(.07f,.74f),new Vector2(.93f,.95f),34);
            var body = Label("Message", dialog, new Vector2(.07f,.30f),new Vector2(.93f,.73f),24);
            var first = Control("Primary", dialog, .06f,.34f,out var firstLabel);
            var second = Control("Secondary", dialog, .36f,.64f,out var secondLabel);
            var close = Control("Dismiss", dialog,.66f,.94f,out var closeLabel);
            closeLabel.text = "Dismiss";

            var serialized = new SerializedObject(presenter);
            void Bind(string key, Object value) => serialized.FindProperty(key).objectReferenceValue = value;
            Bind("source",client); Bind("menuSurface",surface); Bind("panel",dialog.gameObject);
            Bind("gameplay",Object.FindFirstObjectByType<LevelGamePlayManager>(FindObjectsInactive.Include));
            Bind("title",title); Bind("message",body); Bind("first",first); Bind("second",second); Bind("close",close);
            Bind("firstLabel",firstLabel); Bind("secondLabel",secondLabel);
            serialized.FindProperty("menuSafe").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            dialog.gameObject.SetActive(false);
            Selection.activeGameObject = holder;
        }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var node = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent,false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, int pixels)
        {
            var text = Rect(name,parent,min,max).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset;
            text.enableAutoSizing = true;
            text.fontSizeMin = 13;
            text.fontSizeMax = pixels;
            text.color = new Color(.78f,.95f,1f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.richText = false;
            return text;
        }

        static Button Control(string name, Transform parent, float left, float right, out TMP_Text label)
        {
            var rect = Rect(name,parent,new Vector2(left,.07f),new Vector2(right,.25f));
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(.07f,.27f,.39f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            label = Label("Label",rect,Vector2.zero,Vector2.one,24);
            return button;
        }
    }
}
