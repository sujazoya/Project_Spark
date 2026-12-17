using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UIManagement;
using System.IO;
using System;
using UnityEngine.UI;

[InitializeOnLoad]
public static class OmegaBaker
{
    public const string Folder="Assets/ProjectSpark/UIBakerOmega/V2/Resources/";
    public const string Monitor=Folder+"OmegaMasterMonitor.prefab";
    static OmegaBaker(){EditorApplication.delayCall+=Check;}
    static void Check(){
        string request=OmegaRegression.Root+"bake.request";
        if(Application.isPlaying||!File.Exists(request))return;
        File.Move(request,request+"."+DateTime.UtcNow.Ticks);
        try{
            Bake();Verify();OmegaControlCenter.Plan();OmegaControlCenter.Graph();
            File.AppendAllText(OmegaRegression.Root+"Baker.log","Bake and structural checks passed\n");
            EditorApplication.delayCall+=()=>OmegaRegression.Run("verified");
        }catch(Exception e){File.AppendAllText(OmegaRegression.Root+"Baker.log",e.ToString());Debug.LogException(e);}
    }
    public static OmegaSettings Config(){
        var path=Folder+"OmegaSettings.asset";
        var settings=AssetDatabase.LoadAssetAtPath<OmegaSettings>(path);
        if(!settings){
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            settings=ScriptableObject.CreateInstance<OmegaSettings>();AssetDatabase.CreateAsset(settings,path);
        }
        return settings;
    }
    public static void Bake(int selection=-1){
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode to bake");
        Config();
        var scene=EditorSceneManager.NewPreviewScene();
        var go=new GameObject("Omega preview");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
        go.SetActive(false);
        try{
            if(selection==-1||selection==3)Save(OmegaWallView.Bake(go).gameObject,"OmegaWallControls");
            if(selection==3)return;
            if(selection==-1||selection==1){
            var hud=new GameObject("Campaign preview",typeof(RectTransform));
            hud.transform.SetParent(go.transform,false);
            var campaign=hud.AddComponent<ProjectSpark.UI.SparkCampaignPanel>();
            var shell=campaign.BakeCampaign((RectTransform)hud.transform);
            Save(shell.gameObject,"OmegaCampaign");
            var chapter=campaign.BakeChapter(shell.chapterScroll);
            Save(chapter.gameObject,"OmegaChapter");
            var mission=ProjectSpark.AAAArchitecture.SparkAAALevelCard.Create(shell.missionScroll.content);
            Save(mission.gameObject,"OmegaMission");
            }
            if(selection==2){var live=ProjectSpark.SparkV5.Pro.SparkProLivePanel.Build();try{Save(live.gameObject,"OmegaLivePreview");}finally{UnityEngine.Object.DestroyImmediate(live.gameObject);}return;}
            if(selection==1)return;
            var view=go.AddComponent<SparkUIMonitorDashboard>().BakeMonitor();
            if(!view.Valid()||view.GetComponentsInChildren<Button>(true).Length<10)throw new Exception("Incomplete monitor");
            string previous=OmegaRegression.Root+"Monitor.previous";
            if(File.Exists(Monitor))File.Copy(Monitor,previous,true);
            try{
                PrefabUtility.SaveAsPrefabAsset(view.gameObject,Monitor,out var success);
                if(!success)throw new Exception("Prefab save failed");
                Verify();
            }catch{
                if(File.Exists(previous)){File.Copy(previous,Monitor,true);AssetDatabase.ImportAsset(Monitor);}
                throw;
            }
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
    static void Save(GameObject root,string name){
        if(!root)throw new InvalidOperationException(name);
        PrefabUtility.SaveAsPrefabAsset(root,Folder+name+".prefab",out var saved);
        if(!saved)throw new InvalidOperationException("Cannot bake "+name);
    }
    public static void Verify(){
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Monitor);
        if(!prefab||!prefab.GetComponent<OmegaMonitorView>().Valid())throw new Exception("Invalid monitor references");
        var live=Resources.Load<GameObject>("SparkProLivePanel");
        if(!live||live.GetComponent<SparkProLivePanel>().PrefabVersion!=SparkProLivePanel.CurrentPrefabVersion)throw new Exception("Incompatible Live prefab");
        var shell=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"OmegaCampaign.prefab");
        var chapter=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"OmegaChapter.prefab");
        var mission=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"OmegaMission.prefab");
        if(!shell||!shell.GetComponent<ProjectSpark.UI.OmegaCampaignView>().launch||!chapter||!chapter.transform.Find("Number/Chapter Index")||!mission||!mission.GetComponent<ProjectSpark.AAAArchitecture.SparkAAALevelCard>().Button)throw new Exception("Campaign binding mismatch");
        var wall=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"OmegaWallControls.prefab");
        if(!wall||!wall.GetComponent<OmegaWallView>().monitor)throw new Exception("Missing workshop controls");
        foreach(var root in new[]{prefab,live,shell,chapter,mission,wall}){
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)throw new Exception("Missing script on "+t.name);
        }
        Debug.Log("[SparkUIOmega] Verified Live and Master Monitor");
    }
}
