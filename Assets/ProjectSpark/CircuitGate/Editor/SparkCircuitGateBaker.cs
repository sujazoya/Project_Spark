#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.CircuitGate.Editor
{
    public static class SparkCircuitGateBaker
    {
        private const string Root = "Assets/ProjectSpark/CircuitGate";
        private const string PrefabPath = Root + "/SparkCircuitGate.prefab";
        private const string MaterialPath = Root + "/CircuitGate.mat";

        [MenuItem("Tools/Project Spark/Circuit Gate/Bake Overlay Prefab")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) &&
                !EditorUtility.DisplayDialog("Circuit Gate", "Rebuild only the generated Circuit Gate prefab? Back up any custom changes to this prefab first.", "Rebuild", "Cancel"))
                return;

            var plate = PrepareTexture(Root + "/Art/CircuitGate_Plate.png", false);
            var map = PrepareTexture(Root + "/Art/CircuitGate_Route_Map.png", true);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Runtime/CircuitGate.shader");
            var regular = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Jost_400Regular.ttf");
            var bold = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Jost_700Bold.ttf");
            if (!plate || !map || !shader || !regular || !bold)
                throw new InvalidOperationException("Circuit Gate art, shader or font is missing. Copy the full package.");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.shader = shader;
            mat.SetTexture("_MainTex",plate);
            mat.SetTexture("_TraceTex",map);
            mat.SetFloat("_Coverage",0);
            mat.SetFloat("_Progress",-1);
            EditorUtility.SetDirty(mat);

            GameObject root = null;
            Scene temp = EditorSceneManager.NewPreviewScene();
            try
            {
                root = new GameObject("Spark Circuit Gate", typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),
                    typeof(GraphicRaycaster),typeof(AudioSource),typeof(SparkCircuitGate),typeof(SparkGateCoordinator));
                SceneManager.MoveGameObjectToScene(root,temp);
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32767;
                canvas.pixelPerfect = false;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280,720);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1;

                var graphic = new GameObject("Circuit Plate (shader)",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                graphic.transform.SetParent(root.transform,false);
                var gr = graphic.GetComponent<RectTransform>();
                gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
                gr.offsetMin = gr.offsetMax = Vector2.zero;
                var raw = graphic.GetComponent<RawImage>();
                raw.texture = plate;
                raw.material = mat;
                raw.raycastTarget = true;

                var frameGo = new GameObject("Status and branding",typeof(RectTransform),typeof(CanvasGroup));
                frameGo.transform.SetParent(graphic.transform,false);
                var frame = frameGo.GetComponent<RectTransform>();
                frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f,.5f);
                frame.sizeDelta = new Vector2(1280,720);
                frame.anchoredPosition = Vector2.zero;
                var group = frameGo.GetComponent<CanvasGroup>();
                group.alpha = 0;
                group.interactable = false;
                group.blocksRaycasts = false;

                var title = MakeText(frame,"Brand","PROJECT SPARK",bold,33,new Vector2(0,301),new Vector2(460,50),TextAnchor.MiddleCenter,new Color(.88f,.97f,.99f));
                var sub = MakeText(frame,"Subheading","BEYOND THE CIRCUIT",regular,12,new Vector2(0,270),new Vector2(412,25),TextAnchor.MiddleCenter,new Color(.42f,.72f,.77f));
                var status = MakeText(frame,"Loading Status","Preparing laboratory",regular,19,new Vector2(-42,-244),new Vector2(380,35),TextAnchor.MiddleLeft,new Color(.82f,.93f,.95f));
                var pct = MakeText(frame,"Progress Percentage","",regular,19,new Vector2(190,-244),new Vector2(84,35),TextAnchor.MiddleRight,new Color(.38f,.95f,.93f));

                var audio = root.GetComponent<AudioSource>();
                audio.playOnAwake = false; audio.loop = false;
                audio.spatialBlend = 0; audio.volume = 1f;
                var controller = root.GetComponent<SparkCircuitGate>();
                var so = new SerializedObject(controller);
                Bind(so,"visual",raw); Bind(so,"textFrame",frame); Bind(so,"textGroup",group);
                Bind(so,"statusText",status); Bind(so,"percentText",pct); Bind(so,"gateMaterial",mat);
                Bind(so,"audioSource",audio);
                Bind(so,"closeCue",AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Sound/Gate_Close.wav"));
                Bind(so,"readyCue",AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Sound/Gate_Ready.wav"));
                Bind(so,"openCue",AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Sound/Gate_Open.wav"));
                Bind(so,"failureCue",AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Sound/Gate_Failure.wav"));
                so.ApplyModifiedPropertiesWithoutUndo();
                // Graphic stays inactive before the first navigation, including in the editor.
                graphic.SetActive(false);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root,PrefabPath);
                if (!prefab) throw new InvalidOperationException("Circuit Gate prefab bake failed.");
                AssetDatabase.SaveAssetIfDirty(mat);
                Selection.activeObject = prefab;
                EditorGUIUtility.PingObject(prefab);
                Debug.Log("[CircuitGate] Baked prefab: " + PrefabPath + ". Drag once into Bootstrap (or your test scene) as a root object.");
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
                if (temp.IsValid()) EditorSceneManager.ClosePreviewScene(temp);
            }
        }

        private static Texture2D PrepareTexture(string path,bool data)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return null;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = !data;
            ti.mipmapEnabled = false;
            ti.isReadable = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.textureCompression = data ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
            // Route data must not be color-compressed by the Android platform importer.
            if (data)
            {
                var android = ti.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 1024;
                android.format = TextureImporterFormat.RGBA32;
                ti.SetPlatformTextureSettings(android);
            }
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void Bind(SerializedObject so,string name,UnityEngine.Object value)
        {
            var p=so.FindProperty(name);
            if (p==null) throw new InvalidOperationException("Missing Circuit Gate binding: "+name);
            p.objectReferenceValue=value;
        }

        private static Text MakeText(RectTransform parent,string name,string value,Font font,int fontSize,Vector2 pos,Vector2 size,TextAnchor alignment,Color color)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f,.5f);
            rt.anchoredPosition=pos;
            rt.sizeDelta=size;
            var text=go.GetComponent<Text>();
            text.text=value; text.font=font; text.fontSize=fontSize; text.alignment=alignment;
            text.color=color; text.raycastTarget=false; text.supportRichText=false;
            text.horizontalOverflow=HorizontalWrapMode.Wrap; text.verticalOverflow=VerticalWrapMode.Truncate;
            return text;
        }
    }

    [CustomEditor(typeof(SparkCircuitGate))]
    public sealed class SparkCircuitGateInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            var gate=(SparkCircuitGate)target;
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode and select this scene instance. Preview does not change scenes or levels.",MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("State",gate.State.ToString());
            using (new EditorGUI.DisabledScope(gate.IsBusy))
                if (GUILayout.Button("Play Visual Preview")) gate.Preview();
            using (new EditorGUI.DisabledScope(!gate.IsBusy))
                if (GUILayout.Button("Cancel Preview")) gate.CancelPreview();
            // Continuous repaint is editor-only, while the transition is running.
            if (gate.IsBusy) Repaint();
        }
    }
}
#endif
