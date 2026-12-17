using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace ProjectSpark.AAAArchitecture.Editor
{
    public sealed class SparkAAAArchitectWindow:EditorWindow
    {
        private Vector2 scroll;
        [MenuItem(SparkAAAArchitect.Menu+"Open Master Architect",false,0)]
        public static void Open()=>GetWindow<SparkAAAArchitectWindow>("Spark AAA Architect");
        private void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space();EditorGUILayout.LabelField("PROJECT SPARK  /  AAA LEVEL ARCHITECT",EditorStyles.boldLabel);
            var data=AssetDatabase.LoadAssetAtPath<SparkAAACatalog>(SparkAAAArchitect.CatalogPath);
            int present=0,targets=0,blocked=0;if(data!=null)foreach(var level in data.levels){if(level.Present)present++;targets+=level.targets.Count;if(level.blocked)blocked++;}
            EditorGUILayout.LabelField("Generated catalog",data==null?"Not built":$"{data.levels.Count} slots / {present} mapped / {targets} targets / {blocked} blocked");
            EditorGUILayout.HelpBox("Original levels are read-only. Generated presentation is local; gameplay, save and unlock authority stay with the existing systems.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                if(GUILayout.Button("AUDIT & REFRESH CAMPAIGN",GUILayout.Height(34)))Run(()=>SparkAAAArchitect.Scan());
                if(GUILayout.Button("BUILD COMPLETE AAA PRESENTATION",GUILayout.Height(42)))Run(SparkAAAArchitect.BuildMenu);
                if(GUILayout.Button("OPEN GENERATED PREVIEW"))Run(SparkAAAArchitect.OpenScene);
                if(GUILayout.Button("VALIDATE GENERATED ASSETS"))Run(Validate);
                SparkAAAArchitect.AutoRefresh=EditorGUILayout.Toggle("Auto-refresh on asset changes",SparkAAAArchitect.AutoRefresh);
                EditorGUILayout.Space();EditorGUILayout.HelpBox("Artwork is shared through Banner.png. Use the Visual Architect to generate approved studio artwork; legacy preview capture is disabled to protect the original banner.",MessageType.Info);
                if(GUILayout.Button("OPEN AAA VISUAL ARCHITECT"))Run(SparkAAAVisualWindow.Open);
            }
            EditorGUILayout.EndScrollView();
        }
        private static void Run(Action a){try{a();}catch(Exception e){Debug.LogException(e);}}
        [MenuItem(SparkAAAArchitect.Menu+"06 Validate generated assets")]
        public static void Validate()
        {
            var c=AssetDatabase.LoadAssetAtPath<SparkAAACatalog>(SparkAAAArchitect.CatalogPath);
            var card=AssetDatabase.LoadAssetAtPath<GameObject>(SparkAAAArchitect.CardPath);var panel=AssetDatabase.LoadAssetAtPath<GameObject>(SparkAAAArchitect.PanelPath);
            if(c==null||card==null||panel==null||!File.Exists(SparkAAAArchitect.ScenePath))throw new InvalidOperationException("Build is incomplete. Catalog, card, panel and preview scene required.");
            if(card.GetComponent<SparkAAALevelCard>()==null||panel.GetComponent<SparkAAAMissionPanel>()==null||panel.GetComponentsInChildren<TMP_Text>(true).Length==0||panel.GetComponentsInChildren<Button>(true).Length==0)throw new InvalidOperationException("Generated prefab missing components.");
            var keys=new System.Collections.Generic.HashSet<string>();foreach(var e in c.levels)if(!keys.Add(e.key))throw new InvalidOperationException("Duplicate campaign key: "+e.key);
            var so=new SerializedObject(panel.GetComponent<SparkAAAMissionPanel>());
            foreach(var name in new[]{"catalog","cardPrefab","grid","gridLayout","gridScroll","detailScroll","action","search","chapterNext","detailTitle","detailBody"})if(so.FindProperty(name)?.objectReferenceValue==null)throw new InvalidOperationException("Missing panel reference: "+name);
            Debug.Log("[Spark AAA] Generated references and unique campaign keys passed. Runtime behavior and actual gameplay remain untested by this check.");
        }
    }
}
