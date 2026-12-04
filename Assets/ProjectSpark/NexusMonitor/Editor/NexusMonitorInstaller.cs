using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace ProjectSpark.NexusMonitor.Editor
{
    public static class NexusMonitorInstaller
    {
        const string Root="Assets/ProjectSpark/NexusMonitor";
        const string Resource=Root+"/Resources/NexusMonitor";
        const string Generated=Root+"/Generated";
        [MenuItem("Project Spark/Nexus Monitor/01 Generate Prefabs and Material")]
        public static void Generate()
        {
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh();
            var shader=Shader.Find("ProjectSpark/Nexus/ScreenAtmosphere");
            if(shader){var mat=AssetDatabase.LoadAssetAtPath<Material>(Resource+"/NexusScreenFX.mat");if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Resource+"/NexusScreenFX.mat");}}
            var texturePath=Resource+"/NexusBezel.png";var importer=AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if(importer && (importer.mipmapEnabled||importer.maxTextureSize<4096||importer.wrapMode!=TextureWrapMode.Clamp)){importer.mipmapEnabled=false;importer.maxTextureSize=4096;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();}
            var chipImporter=AssetImporter.GetAtPath(Resource+"/NexusChipArt.png") as TextureImporter;
            if(chipImporter&&(chipImporter.mipmapEnabled||chipImporter.wrapMode!=TextureWrapMode.Clamp)){chipImporter.mipmapEnabled=false;chipImporter.wrapMode=TextureWrapMode.Clamp;chipImporter.SaveAndReimport();}
            SavePrefab(false);SavePrefab(true);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            if(!TMP_Settings.defaultFontAsset)Debug.LogWarning("Nexus Monitor: import TMP Essential Resources, or assign a TMP font in the prefab inspector.");
            Debug.Log("Nexus Monitor: generated overlay and world-space prefabs, plus screen material. Use the add-to-scene commands.");
        }
        static void SavePrefab(bool world)
        {
            string path=Generated+(world?"/NexusWorldMonitor.prefab":"/NexusOverlayMonitor.prefab");
            if(AssetDatabase.LoadAssetAtPath<GameObject>(path))return; // Never overwrite user-adjusted prefabs.
            var go=new GameObject(world?"Nexus World Monitor":"Nexus Overlay Monitor",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(NexusLiveMonitor));
            try{
                var canvas=go.GetComponent<Canvas>();canvas.renderMode=world?RenderMode.WorldSpace:RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=world?0:70;
                var rect=go.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(1920,1080);rect.localScale=world?Vector3.one*.0006f:Vector3.one;
                var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;scaler.dynamicPixelsPerUnit=1;
                go.GetComponent<NexusLiveMonitor>().SetFont(TMP_Settings.defaultFontAsset);
                PrefabUtility.SaveAsPrefabAsset(go,path);
            }finally{Object.DestroyImmediate(go);}
        }
        [MenuItem("Project Spark/Nexus Monitor/02 Add Overlay to Current Scene")]
        static void AddOverlay(){Add(false);}
        [MenuItem("Project Spark/Nexus Monitor/03 Add World Monitor to Current Scene")]
        static void AddWorld(){Add(true);}
        static void Add(bool world)
        {
            Generate();string path=Generated+(world?"/NexusWorldMonitor.prefab":"/NexusOverlayMonitor.prefab");var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab)return;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);Undo.RegisterCreatedObjectUndo(go,"Add Nexus Monitor");
            var m=Object.FindFirstObjectByType<LevelGamePlayManager>();if(m){var so=new SerializedObject(go.GetComponent<NexusLiveMonitor>());so.FindProperty("manager").objectReferenceValue=m;so.ApplyModifiedProperties();}
            if(world){var camera=Camera.main;go.GetComponent<Canvas>().worldCamera=camera;if(camera){go.transform.position=camera.transform.position+camera.transform.forward*1.5f;go.transform.rotation=camera.transform.rotation;}}
            if(!Object.FindFirstObjectByType<EventSystem>()){
                var e=new GameObject("EventSystem",typeof(EventSystem));Undo.RegisterCreatedObjectUndo(e,"Add monitor EventSystem");
                #if ENABLE_INPUT_SYSTEM
                e.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
                #else
                e.AddComponent<StandaloneInputModule>();
                #endif
            }
            Selection.activeGameObject=go;EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log(m?"Nexus Monitor assigned the existing LevelGamePlayManager.":"Nexus Monitor installed. No active manager found; it will show offline until bound.");
        }
        [MenuItem("Project Spark/Nexus Monitor/04 Validate Scene Integration")]
        static void Validate(){var monitor=Object.FindFirstObjectByType<NexusLiveMonitor>();var manager=Object.FindFirstObjectByType<LevelGamePlayManager>();Debug.Log($"Nexus monitor: {(monitor?"present":"missing")} | gameplay manager: {(manager?"present":"missing")} | EventSystem: {(Object.FindFirstObjectByType<EventSystem>()?"present":"missing")} | TMP font: {(TMP_Settings.defaultFontAsset?"present":"missing")} | active electrical evaluation: {(manager&&manager.HasCurrentElectricalEvaluation?"ready":"not ready")}");}
    }
}
