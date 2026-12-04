using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
namespace ProjectSpark.NexusFit.EditorTools {
 public static class SparkNexusFitEditor {
  const string Root="Assets/ProjectSpark/NexusMonitorFit/";
  static RectTransform Host(){var selected=Selection.activeTransform;for(var t=selected;t;t=t.parent)if(t.Find("Motitor Boady")&&t.Find("controller"))return t as RectTransform;if(selected){var all=selected.GetComponentsInChildren<RectTransform>(true);RectTransform found=null;foreach(var r in all)if(r.Find("Motitor Boady")&&r.Find("controller")){if(found)return null;found=r;}if(found)return found;}return null;}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V10")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V8")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V7")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V6")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V5")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Upgrade Selected Monitor V4")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Attach to Selected Monitor (existing bezel)")]
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Attach to Selected Monitor (with supplied bezel)")]
  static void Upgrade(){if(EditorApplication.isPlaying){EditorUtility.DisplayDialog("NEXUS V10","Exit Play Mode before changing scene setup.","OK");return;}var host=Host();if(!host){EditorUtility.DisplayDialog("NEXUS V10","Select MonitorScreen canvas or Motitor Parent from your supplied prefab hierarchy.","OK");return;}var fits=host.GetComponentsInChildren<SparkNexusFit>(true);if(fits.Length>1){EditorUtility.DisplayDialog("NEXUS V10","More than one NEXUS Fit component found. Keep only the intended monitor adapter before upgrading.","OK");return;}var source=host.GetComponentInParent<SparkLevelMonitor>();SparkNexusFit fit;if(fits.Length==1){fit=fits[0];Undo.RecordObject(fit,"Upgrade NEXUS monitor");var so=new SerializedObject(fit);so.FindProperty("drawFrame").boolValue=false;if(source&&source.Manager&&!so.FindProperty("manager").objectReferenceValue)so.FindProperty("manager").objectReferenceValue=source.Manager;so.ApplyModifiedProperties();}else{var g=new GameObject("NEXUS Monitor - Fitted",typeof(RectTransform));Undo.RegisterCreatedObjectUndo(g,"Create NEXUS V9 adapter");g.layer=host.gameObject.layer;var r=(RectTransform)g.transform;r.SetParent(host.Find("Motitor Boady"),false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;fit=Undo.AddComponent<SparkNexusFit>(g);fit.Configure(source?source.Manager:null,null,TMP_Settings.defaultFontAsset,false);}PrefabUtility.RecordPrefabInstancePropertyModifications(fit);EditorUtility.SetDirty(fit);if(host.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(host.gameObject.scene);Selection.activeGameObject=fit.gameObject;Debug.Log("[NEXUS V10] Adapter ready. Original bezel and window callbacks retained. Enter Play Mode to render.",fit);}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Apply V10 Sci-Fi Defaults")]
  static void ApplySciFiDefaults(){
   if(EditorApplication.isPlaying){Debug.LogWarning("Exit Play Mode before applying serialized defaults.");return;}
   var host=Host();if(!host){Debug.LogWarning("Select the existing NEXUS monitor hierarchy.");return;}
   var fits=host.GetComponentsInChildren<SparkNexusFit>(true);if(fits.Length!=1){Debug.LogWarning("Expected exactly one monitor adapter; use Upgrade Selected Monitor V10 first.",host);return;}
   var fit=fits[0];Undo.RecordObject(fit,"Apply V10 Sci-Fi Defaults");var so=new SerializedObject(fit);
   so.FindProperty("proceduralSurfaces").boolValue=true;so.FindProperty("metalFinish").floatValue=.26f;so.FindProperty("surfaceDetail").floatValue=1f;so.FindProperty("displayPreset").intValue=3;so.FindProperty("animationHz").intValue=24;so.FindProperty("opticalEffects").boolValue=true;so.FindProperty("opticsStrength").floatValue=.48f;
   so.ApplyModifiedProperties();PrefabUtility.RecordPrefabInstancePropertyModifications(fit);EditorUtility.SetDirty(fit);if(fit.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(fit.gameObject.scene);Debug.Log("[NEXUS V10] Sci-Fi defaults applied. Save the scene or prefab and enter Play Mode.",fit);
  }
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Audit Selected Monitor")]
  static void Audit(){var host=Host();if(!host){Debug.LogWarning("[NEXUS V10] No unambiguous supplied monitor hierarchy selected.");return;}var fits=host.GetComponentsInChildren<SparkNexusFit>(true);var controller=host.Find("controller");Debug.Log("[NEXUS V10] Host: "+host.name+" | dimensions: "+host.rect.size+" | adapters: "+fits.Length+" | native window buttons: "+controller.GetComponentsInChildren<Button>(true).Length+" | native grid: "+(host.Find("Motitor Boady/Grid")!=null),host);}
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Capture Actual Game View PNG")]
  static void Capture(){
   if(!EditorApplication.isPlaying){EditorUtility.DisplayDialog("NEXUS V10","Enter Play Mode and open your actual workshop monitor first.","OK");return;}
   string path=EditorUtility.SaveFilePanel("Capture actual Game view","","NEXUS_V10_Unity_Capture.png","png");if(string.IsNullOrEmpty(path))return;
   ScreenCapture.CaptureScreenshot(path);Debug.Log("[NEXUS V10] Unity requested a real Game view capture: "+path+". File is written by Unity after the frame renders.");
  }
  [MenuItem("Tools/Project Spark/NEXUS Frame Fit/Validate Live Monitor")]
  static void ValidateLive(){
   var host=Host();if(!host){Debug.LogWarning("Select the native monitor hierarchy first.");return;}
   var layer=host.Find("NEXUS V9 Foreground");var fits=host.GetComponentsInChildren<SparkNexusFit>(true);
   if(!EditorApplication.isPlaying||!layer){Debug.LogWarning("Enter Play Mode to inspect the actual generated layer. Adapter count: "+fits.Length,host);return;}
   var graphics=layer.GetComponentsInChildren<Graphic>(true);var labels=layer.GetComponentsInChildren<TMP_Text>(true);int missingFonts=0;
   foreach(var label in labels)if(!label.font)missingFonts++;
   var shader=Resources.Load<Shader>("NexusV9/ScreenOptics");var surfaceShader=Resources.Load<Shader>("NexusV9/InstrumentSurface");var fallbackShader=Resources.Load<Shader>("NexusV7/InstrumentSurface");int surfaces=0,fallbackSurfaces=0;var materials=new System.Collections.Generic.HashSet<Material>();foreach(var graphic in graphics){var m=graphic.material;if(m&&surfaceShader&&m.shader==surfaceShader){surfaces++;materials.Add(m);}else if(m&&fallbackShader&&m.shader==fallbackShader)fallbackSurfaces++;}var canvas=host.GetComponentInParent<Canvas>();
   Debug.Log("[NEXUS V10] Live monitor | native host "+host.rect.size+" | adapters "+fits.Length+" | graphics "+graphics.Length+" | labels "+labels.Length+" | missing fonts "+missingFonts+" | procedural surfaces "+surfaces+" | V7 fallback surfaces "+fallbackSurfaces+" | shared surface materials "+materials.Count+" | surface shader supported "+(surfaceShader&&surfaceShader.isSupported)+" | optics supported "+(shader&&shader.isSupported)+" | input raycaster "+(canvas&&canvas.GetComponent<GraphicRaycaster>()!=null),host);
   if(fits.Length!=1||missingFonts>0||surfaces==0)Debug.LogWarning("[NEXUS V10] Resolve the reported live monitor references before visual approval.",host);
  }

 }
 public sealed class NexusV9TextureImport : AssetPostprocessor {
  void OnPreprocessTexture(){
   if(!assetPath.StartsWith("Assets/ProjectSpark/NexusMonitorFit/Resources/NexusV9/",System.StringComparison.Ordinal)||!assetPath.EndsWith(".png",System.StringComparison.OrdinalIgnoreCase))return;
   var t=(TextureImporter)assetImporter;bool micro=assetPath.EndsWith("/Microfinish.png",System.StringComparison.Ordinal);
   t.textureType=TextureImporterType.Default;t.sRGBTexture=!micro;t.alphaIsTransparency=!micro;t.mipmapEnabled=micro;t.textureCompression=TextureImporterCompression.Uncompressed;t.wrapMode=micro?TextureWrapMode.Repeat:TextureWrapMode.Clamp;t.filterMode=micro?FilterMode.Trilinear:FilterMode.Bilinear;t.anisoLevel=micro?4:1;t.npotScale=TextureImporterNPOTScale.None;t.maxTextureSize=micro?1024:1024;t.isReadable=false;
  }
 }
 // Scope importer changes to new existing NEXUS V6 artwork only.
 public sealed class NexusV6TextureImport : AssetPostprocessor {
  void OnPreprocessTexture(){
   if(!assetPath.StartsWith("Assets/ProjectSpark/NexusMonitorFit/Resources/NexusV6/",System.StringComparison.Ordinal)||!assetPath.EndsWith(".png",System.StringComparison.OrdinalIgnoreCase))return;
   var t=(TextureImporter)assetImporter;t.textureType=TextureImporterType.Default;t.sRGBTexture=true;t.alphaIsTransparency=true;t.mipmapEnabled=false;t.textureCompression=TextureImporterCompression.Uncompressed;t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.npotScale=TextureImporterNPOTScale.None;t.maxTextureSize=1024;
  }
 }

}
