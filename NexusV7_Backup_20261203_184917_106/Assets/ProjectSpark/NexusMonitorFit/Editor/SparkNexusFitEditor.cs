using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
namespace ProjectSpark.NexusFit.EditorTools {
 public static class SparkNexusFitEditor {
  const string Root="Assets/ProjectSpark/NexusMonitorFit/";
  static Sprite Frame(){string path=Root+"MonitorFrame.png";var imp=AssetImporter.GetAtPath(path) as TextureImporter;if(!imp)throw new System.InvalidOperationException("MonitorFrame.png missing");if(imp.textureType!=TextureImporterType.Sprite||imp.spriteImportMode!=SpriteImportMode.Single||imp.maxTextureSize<2048){imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;imp.mipmapEnabled=false;imp.alphaIsTransparency=false;imp.maxTextureSize=2048;imp.SaveAndReimport();}return AssetDatabase.LoadAssetAtPath<Sprite>(path);}
  static GameObject Create(RectTransform host,bool bezel){var old=host.GetComponentInChildren<SparkNexusFit>(true);if(old){Selection.activeGameObject=old.gameObject;return old.gameObject;}var source=host.GetComponentInParent<SparkLevelMonitor>();if(!source)source=host.GetComponentInChildren<SparkLevelMonitor>(true);var g=new GameObject("NEXUS Monitor - Fitted",typeof(RectTransform));Undo.RegisterCreatedObjectUndo(g,"Create fitted monitor");var r=(RectTransform)g.transform;r.SetParent(host,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;var fit=Undo.AddComponent<SparkNexusFit>(g);var t=host.GetComponentInChildren<TMP_Text>(true);fit.Configure(source?source.Manager:null,Frame(),t?t.font:TMP_Settings.defaultFontAsset,bezel);EditorUtility.SetDirty(fit);Selection.activeGameObject=g;return g;}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Attach to Selected Monitor (with supplied bezel)")]
  static void Attach(){var r=Selection.activeTransform as RectTransform;if(!r||!r.GetComponentInParent<Canvas>()){EditorUtility.DisplayDialog("NEXUS Frame Fit","Select the full monitor RectTransform under an existing Canvas, not an individual text label.","OK");return;}Create(r,true);}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Attach to Selected Monitor (existing bezel)")]
  static void Overlay(){var r=Selection.activeTransform as RectTransform;if(!r||!r.GetComponentInParent<Canvas>()){EditorUtility.DisplayDialog("NEXUS Frame Fit","Select the full monitor RectTransform under an existing Canvas.","OK");return;}Create(r,false);}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Create Standalone Prefab")]
  static void Prefab(){var g=new GameObject("NEXUS Fitted Monitor",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));var r=(RectTransform)g.transform;r.sizeDelta=new Vector2(1672,941);g.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;var fit=g.AddComponent<SparkNexusFit>();fit.Configure(null,Frame(),TMP_Settings.defaultFontAsset,true);PrefabUtility.SaveAsPrefabAsset(g,Root+"NexusFittedMonitor.prefab");Object.DestroyImmediate(g);AssetDatabase.SaveAssets();Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"NexusFittedMonitor.prefab");}
 }
}
