using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using ProjectSpark.GlobalServices.Commerce;
namespace ProjectSpark.GlobalServices.Commerce.Editor
{
    public sealed class SparkCommerceWindow : EditorWindow
    {
        const string Root="Assets/ProjectSpark/GlobalServices/Commerce/Generated";
        const string CatalogPath=Root+"/SparkCommerceCatalog.asset";
        const string ScenePath=Root+"/SparkCommercePreview.unity";
        static string Reports=>Path.Combine(Directory.GetCurrentDirectory(),"Reports/SparkGlobalServices/CommerceV5");
        [MenuItem("Project Spark/Global Services/Commerce V5")]
        static void Open()=>GetWindow<SparkCommerceWindow>("Spark Commerce V5");
        SparkCommercePreview observer;
        void OnGUI(){
            EditorGUILayout.LabelField("SPARK // COMMERCE V5",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Development preview only. Real purchase, restore, acknowledge and entitlement operations are blocked.",MessageType.Info);
            observer=(SparkCommercePreview)EditorGUILayout.ObjectField("Preview instance",observer,typeof(SparkCommercePreview),true);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("Create / locate preview catalog"))Selection.activeObject=GetCatalog();
                if(GUILayout.Button("Generate isolated preview scene"))Generate();
                if(GUILayout.Button("Open preview scene"))OpenScene();
            }
            if(GUILayout.Button("Run 18 local policy tests"))Tests();
            if(GUILayout.Button("Export environment audit"))Audit();
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))if(GUILayout.Button("Export Play Mode preview evidence"))Evidence();
            if(GUILayout.Button("Open reports folder")){Directory.CreateDirectory(Reports);EditorUtility.RevealInFinder(Reports);}
        }
        static SparkCommerceCatalog GetCatalog(){Directory.CreateDirectory(Root);AssetDatabase.Refresh();var c=AssetDatabase.LoadAssetAtPath<SparkCommerceCatalog>(CatalogPath);if(c!=null)return c;c=CreateInstance<SparkCommerceCatalog>();AssetDatabase.CreateAsset(c,CatalogPath);AssetDatabase.SaveAssets();return c;}
        static void Generate(){if(File.Exists(ScenePath)){Debug.Log("Existing Commerce preview preserved.");return;}if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;var catalog=GetCatalog();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var root=new GameObject("Spark Commerce Preview");root.AddComponent<SparkCommercePreview>().Catalog=catalog;var ev=new GameObject("EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            ev.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            ev.AddComponent<StandaloneInputModule>();
#endif
            var cam=new GameObject("Preview Camera",typeof(Camera));cam.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;cam.GetComponent<Camera>().backgroundColor=new Color(.025f,.065f,.10f);if(!EditorSceneManager.SaveScene(scene,ScenePath))Debug.LogError("Commerce preview save failed.");else Debug.Log("Commerce preview generated; build settings unchanged.");}
        static void OpenScene(){if(!File.Exists(ScenePath)){Debug.LogWarning("Generate preview first.");return;}if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);}
        static void Write(string file,string text){Directory.CreateDirectory(Reports);File.WriteAllText(Path.Combine(Reports,file),text);Debug.Log("Commerce report: "+file);}
        static void Tests(){int pass=0,fail=0;var s=new StringBuilder();void Check(string name,bool ok){if(ok)pass++;else fail++;s.AppendLine((ok?"PASS ":"FAIL ")+name);}var p=SparkCommercePolicy.Defaults();var k=CommerceKind.Subscription;Check("catalog valid",SparkCommercePolicy.ValidCatalog(p));Check("five proposed products",p.Length==5);Check("all unapproved",Array.TrueForAll(p,x=>!x.approved));Check("empty catalog rejected",!SparkCommercePolicy.ValidCatalog(new CommerceProduct[0]));Check("duplicate rejected",!SparkCommercePolicy.ValidCatalog(new[]{p[0],p[0]}));Check("null row rejected",!SparkCommercePolicy.ValidCatalog(new CommerceProduct[]{null}));Check("purchase blocked",!SparkCommercePolicy.CanPurchase);Check("grant blocked",!SparkCommercePolicy.CanGrantRealEntitlement);Check("ack blocked",!SparkCommercePolicy.CanAcknowledge);Check("restore blocked",!SparkCommercePolicy.CanRestoreReal);Check("pending no access",!SparkCommercePolicy.PreviewAccess(PreviewState.Pending,200,100,k));Check("active",SparkCommercePolicy.PreviewAccess(PreviewState.Active,200,100,k));Check("grace",SparkCommercePolicy.PreviewAccess(PreviewState.Grace,200,100,k));Check("cancelled but unexpired",SparkCommercePolicy.PreviewAccess(PreviewState.CancelledActive,200,100,k));Check("expiry boundary",!SparkCommercePolicy.PreviewAccess(PreviewState.Active,100,100,k));Check("revoked",!SparkCommercePolicy.PreviewAccess(PreviewState.Revoked,200,100,k));Check("permanent active",SparkCommercePolicy.PreviewAccess(PreviewState.Active,0,100,CommerceKind.Permanent));Check("permanent pending",!SparkCommercePolicy.PreviewAccess(PreviewState.Pending,0,100,CommerceKind.Permanent));s.AppendLine($"TOTAL {pass} passed, {fail} failed");Write("CommerceTests.txt",s.ToString());}
        static void Audit(){string iap="NOT_DETECTED";foreach(var p in UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages())if(p.name=="com.unity.purchasing")iap=p.version;Write("CommerceEnvironment.txt",$"Unity={Application.unityVersion}\nPackage={Application.identifier}\nUnityIAP={iap}\nCatalog={File.Exists(CatalogPath)}\nPreview={File.Exists(ScenePath)}\nRealPurchase=BLOCKED\nRealEntitlements=BLOCKED\nBackend=NOT_VERIFIED\n");}
        void Evidence(){if(observer==null){var roots=SceneManager.GetActiveScene().GetRootGameObjects();foreach(var r in roots){observer=r.GetComponentInChildren<SparkCommercePreview>(true);if(observer!=null)break;}}if(observer==null){Debug.LogWarning("Assign active preview first.");return;}Write("CommercePlayModeEvidence.txt",$"Built={observer.Built}\nProducts={observer.ProductCount}\nSelected={observer.Selected}\nSimulation={observer.State}\nRealPurchase=BLOCKED\nRealEntitlements=BLOCKED\n");}
    }
}
