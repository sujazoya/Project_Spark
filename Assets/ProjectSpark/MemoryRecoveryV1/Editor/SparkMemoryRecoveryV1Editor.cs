using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.Gameplay;

internal static class SparkMemoryRecoveryV1Editor
{
    const string Original = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/Levels/LevelLayoutCatalog/SparkLevelLayoutCatalog.asset";
    const string ScenePath = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
    const string Root = "Assets/ProjectSpark/MemoryRecoveryV1/Generated";
    const string Runtime = Root + "/RuntimeLayoutCatalog.asset";
    const string Links = Root + "/Resources/SparkMemoryRecoveryV1";
    const string Prefix = "SparkMemoryRecoveryV1/";
    const string Menu = "Project Spark/Memory Recovery V1/";
    sealed class Mapping { public SparkLevelDefinition Level; public SparkLevelLayout Prefab; public string Guid; }
    static List<Mapping> ReadOriginal()
    {
        var source = AssetDatabase.LoadAssetAtPath<SparkLevelLayoutCatalog>(Original);
        if (!source) throw new InvalidOperationException("Original catalog missing");
        var entries = new SerializedObject(source).FindProperty("entries");
        var result = new List<Mapping>();
        var ids = new Dictionary<string, Mapping>(StringComparer.OrdinalIgnoreCase);
        var keys = new Dictionary<string, SparkLevelLayout>();
        for (int i=0; i<entries.arraySize; i++)
        {
            var row = entries.GetArrayElementAtIndex(i);
            var level = row.FindPropertyRelative("level").objectReferenceValue as SparkLevelDefinition;
            var prefab = row.FindPropertyRelative("prefab").objectReferenceValue as SparkLevelLayout;
            if (!level || !prefab || prefab.LevelDefinition != level || string.IsNullOrWhiteSpace(level.LevelId))
                throw new InvalidOperationException("Invalid original row " + i);
            var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Missing prefab GUID at " + i);
            var m = new Mapping { Level=level, Prefab=prefab, Guid=guid };
            if (ids.TryGetValue(level.LevelId,out var prior) && (prior.Level != level || prior.Prefab != prefab))
                throw new InvalidOperationException("Conflicting ID " + level.LevelId);
            if (keys.TryGetValue(guid,out var old) && old != prefab) throw new InvalidOperationException("Ambiguous prefab subobject " + guid);
            ids[level.LevelId]=m; keys[guid]=prefab; result.Add(m);
        }
        if (ids.Count != 130 || result.Count != 131 || keys.Count != 130)
            throw new InvalidOperationException($"Snapshot expected 131 rows / 130 unique IDs and prefabs; found {result.Count}/{ids.Count}/{keys.Count}. Stop for review.");
        return result;
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent=Path.GetDirectoryName(path).Replace('\\','/');
        EnsureFolder(parent);
        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(path)))) throw new IOException("Cannot create " + path);
    }
    static SparkLevelLayoutLoader GetLoader()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode");
        var scene=SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty) throw new InvalidOperationException("Open MainMenu and save changes first");
        var loaders=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<SparkLevelLayoutLoader>(true)).ToArray();
        if (loaders.Length != 1) throw new InvalidOperationException("Expected exactly one layout loader, found " + loaders.Length);
        return loaders[0];
    }
    static SparkLevelLayoutCatalog Current(SparkLevelLayoutLoader loader) => new SerializedObject(loader).FindProperty("catalog").objectReferenceValue as SparkLevelLayoutCatalog;
    static void Bind(SparkLevelLayoutLoader loader, SparkLevelLayoutCatalog catalog)
    {
        Undo.RecordObject(loader,"Spark memory catalog binding");
        var so=new SerializedObject(loader); so.FindProperty("catalog").objectReferenceValue=catalog; so.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(loader);
        EditorSceneManager.MarkSceneDirty(loader.gameObject.scene);
    }
    static void ValidateGenerated(List<Mapping> rows, SparkLevelLayoutCatalog catalog)
    {
        if (!catalog) throw new InvalidOperationException("Generated catalog missing");
        var es=new SerializedObject(catalog).FindProperty("entries");
        if (es.arraySize!=rows.Count) throw new InvalidOperationException("Row count mismatch");
        for (int i=0;i<rows.Count;i++)
        {
            var m=rows[i]; var r=es.GetArrayElementAtIndex(i);
            if (r.FindPropertyRelative("level").objectReferenceValue!=m.Level || r.FindPropertyRelative("prefab").objectReferenceValue!=null || r.FindPropertyRelative("resourceKey").stringValue!=Prefix+m.Guid)
                throw new InvalidOperationException("Catalog mapping mismatch " + i);
            var link=AssetDatabase.LoadAssetAtPath<SparkMemoryLayoutLink>(Links+"/"+m.Guid+".asset");
            if (!link || link.Prefab!=m.Prefab) throw new InvalidOperationException("Link mismatch " + i);
        }
        var originalPrefabPaths=new HashSet<string>(rows.Select(m=>AssetDatabase.GetAssetPath(m.Prefab)));
        if (AssetDatabase.GetDependencies(Runtime,true).Any(originalPrefabPaths.Contains)) throw new InvalidOperationException("Runtime catalog still depends on a layout prefab");
    }
    [MenuItem(Menu+"1 - Audit Original (Read Only)")]
    static void Audit()
    {
        try { var rows=ReadOriginal(); var loader=GetLoader(); Debug.Log($"[SparkMemoryV1] 131 rows / 130 mappings validated. Bound={AssetDatabase.GetAssetPath(Current(loader))}. Saved scene dependency paths={AssetDatabase.GetDependencies(ScenePath,true).Length}. No edits."); }
        catch(Exception ex){ Debug.LogError("[SparkMemoryV1] "+ex.Message); }
    }
    [MenuItem(Menu+"2 - Prepare Experiment and Bind")]
    static void Prepare()
    {
        try
        {
            var rows=ReadOriginal(); var loader=GetLoader();
            if (AssetDatabase.GetAssetPath(Current(loader))!=Original) throw new InvalidOperationException("Original catalog must be bound first");
            if (AssetDatabase.IsValidFolder(Root)) throw new InvalidOperationException("Generated folder already exists. Use Verify or rollback; do not overwrite.");
            if (!EditorUtility.DisplayDialog("Disposable project copy ONLY", "Creates 130 lightweight Resources links and a runtime catalog, then changes MainMenu's catalog binding. No original prefab moves. Save the scene manually only after reviewing. Continue?", "Prepare", "Cancel")) return;
            EnsureFolder(Links);
            foreach(var m in rows.GroupBy(x=>x.Guid).Select(g=>g.First()))
            {
                var link=ScriptableObject.CreateInstance<SparkMemoryLayoutLink>();
                var so=new SerializedObject(link); so.FindProperty("prefab").objectReferenceValue=m.Prefab; so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(link,Links+"/"+m.Guid+".asset");
            }
            var catalog=ScriptableObject.CreateInstance<SparkLevelLayoutCatalog>();
            var serial=new SerializedObject(catalog); var entries=serial.FindProperty("entries"); entries.arraySize=rows.Count;
            for(int i=0;i<rows.Count;i++)
            {
                var r=entries.GetArrayElementAtIndex(i); r.FindPropertyRelative("level").objectReferenceValue=rows[i].Level;
                r.FindPropertyRelative("prefab").objectReferenceValue=null; r.FindPropertyRelative("resourceKey").stringValue=Prefix+rows[i].Guid;
            }
            serial.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.CreateAsset(catalog,Runtime); AssetDatabase.SaveAssets();
            ValidateGenerated(rows,catalog); Bind(loader,catalog);
            Debug.Log("[SparkMemoryV1] 131 rows / 130 links validated; runtime catalog contains no transitive layout prefab dependency. Scene binding changed but NOT saved. Review and Ctrl+S, then Verify.");
        }
        catch(Exception ex){ Debug.LogError("[SparkMemoryV1] Stopped: "+ex+". Partial generated assets may remain; original catalog and prefabs were not edited. Inspect before retry."); }
    }
    [MenuItem(Menu+"3 - Verify Saved Experiment")]
    static void Verify()
    {
        try
        {
            var rows=ReadOriginal(); var loader=GetLoader(); var catalog=Current(loader);
            if(AssetDatabase.GetAssetPath(catalog)!=Runtime) throw new InvalidOperationException("Runtime catalog is not bound");
            ValidateGenerated(rows,catalog);
            var deps=new HashSet<string>(AssetDatabase.GetDependencies(ScenePath,true));
            var remaining=rows.Select(m=>AssetDatabase.GetAssetPath(m.Prefab)).Distinct().Where(deps.Contains).ToArray();
            var report=$"[SparkMemoryV1] Mapping validation PASS: 130/130. Saved MainMenu dependencies={deps.Count}. Layout prefabs still reachable={remaining.Length}. Original catalog reachable={deps.Contains(Original)}. This is dependency evidence, not RAM measurement.\n"+string.Join("\n",remaining);
            Directory.CreateDirectory("Reports/SparkMemoryRecoveryV1"); File.WriteAllText("Reports/SparkMemoryRecoveryV1/Verification.txt",report); Debug.Log(report);
            if(remaining.Length!=0 || deps.Contains(Original)) Debug.LogWarning("[SparkMemoryV1] Other scene references remain. Do not claim complete isolation.");
        } catch(Exception ex){ Debug.LogError("[SparkMemoryV1] "+ex); }
    }
    [MenuItem(Menu+"4 - Restore Original Scene Binding")]
    static void Restore()
    {
        try { var loader=GetLoader(); if(AssetDatabase.GetAssetPath(Current(loader))!=Runtime) throw new InvalidOperationException("Expected generated binding");
            if(!EditorUtility.DisplayDialog("Restore authoring catalog", "Restore original binding? Save scene manually afterwards. Generated links are retained until reviewed.", "Restore", "Cancel"))return;
            var source=AssetDatabase.LoadAssetAtPath<SparkLevelLayoutCatalog>(Original); if(!source)throw new InvalidOperationException("Original missing"); Bind(loader,source); Debug.Log("[SparkMemoryV1] Original catalog restored; save MainMenu manually. Generated assets remain."); }
        catch(Exception ex){Debug.LogError("[SparkMemoryV1] "+ex.Message);}
    }
}
