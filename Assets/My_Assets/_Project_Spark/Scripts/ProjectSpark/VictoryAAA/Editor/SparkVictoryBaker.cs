using System;
using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ProjectSpark.Gameplay;
using ProjectSpark.FinalCharacter;

namespace ProjectSpark.Victory.Editor
{
    public static class SparkVictoryBaker
    {
        const string Menu = "Tools/Project Spark/Victory OMEGA V2/";
        const string ScenePath = "Assets/My_Assets/_Project_Spark/Scenes/MainMenu/MainMenu.unity";
        const string AudioPath = "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/VictoryAAA/VictoryChime.wav";
        static readonly Color Ink = new Color32(6,18,30,252), Deep = new Color32(11,34,47,255), Cyan = new Color32(49,218,239,255), Muted = new Color32(145,188,202,255), White = new Color32(231,248,255,255), Gold = new Color32(255,200,94,255);
        static TMP_FontAsset font;
        static Scene RequireScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 || !scene.isLoaded || scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException("Open only the saved MainMenu scene in Edit Mode and save intentional changes first.");
            return scene;
        }
        static List<T> All<T>(Scene scene) where T:Component
        {
            var results = new List<T>();
            foreach(GameObject root in scene.GetRootGameObjects()) results.AddRange(root.GetComponentsInChildren<T>(true));
            return results;
        }
        static LevelGamePlayManager GetManager(Scene scene)
        {
            var all = All<LevelGamePlayManager>(scene);
            if (all.Count != 1 || !all[0].gameObject.activeInHierarchy || !all[0].enabled)
                throw new InvalidOperationException("Expected exactly one enabled, active native level manager in MainMenu; found " + all.Count);
            return all[0];
        }
        static bool AutoAdvance(LevelGamePlayManager manager)
        {
            var field = new SerializedObject(manager).FindProperty("autoAdvanceOnCompletion");
            if (field == null) throw new InvalidOperationException("Native auto-advance property is unavailable. Review current manager source before baking.");
            return field.boolValue;
        }
        static TMP_FontAsset Font()
        {
            if (TMP_Settings.defaultFontAsset) return TMP_Settings.defaultFontAsset;
            foreach(string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            {
                var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (f && f.HasCharacter('A') && f.HasCharacter('0')) return f;
            }
            throw new InvalidOperationException("No suitable TMP font asset found. Import TMP Essentials or assign a project font.");
        }
        [MenuItem(Menu+"01 Preview native bindings (Read Only)")]
        public static void Inspect()
        {
            Scene scene = RequireScene(); var manager = GetManager(scene); font = Font();
            bool auto = AutoAdvance(manager);
            var directors = All<SparkVictoryDirector>(scene); var faces = All<SparkFinalFaceSignals>(scene);
            Debug.Log($"[SparkVictory] PREVIEW: native manager={manager.name}; levels={manager.LevelCount}; autoAdvance={auto}; existing victory={directors.Count}; face candidates={faces.Count}; font={font.name}.");
            if (auto) Debug.LogWarning("[SparkVictory] Auto-advance is ON. The native next level may begin immediately, so celebration cannot stay visible. Turn Auto Advance On Completion off in the manager Inspector if you want manual Next Level. This tool will not change it.");
        }
        [MenuItem(Menu+"02 Bake or upgrade victory UI (Undoable)")]
        public static void Bake()
        {
            Scene scene = RequireScene(); var manager = GetManager(scene); font = Font();
            var existing=All<SparkVictoryDirector>(scene);
            if(existing.Count>1) throw new InvalidOperationException("Multiple victory directors. Resolve duplicates first.");
            var old=existing.Count==1?existing[0]:null;
            if(old && (old.gameObject.name!="SPARK Victory AAA V1" || old.transform.parent || !old.GetComponent<Canvas>() || !old.visualRoot || !old.visualRoot.transform.IsChildOf(old.transform)))
                throw new InvalidOperationException("Existing victory is not the standard V1 root. Use Validate or review custom bindings before replacement.");
            if (AutoAdvance(manager)) throw new InvalidOperationException("Native auto-advance is enabled. Disable it intentionally in the level manager Inspector and save before baking the manual Next Level celebration.");
            var faces = All<SparkFinalFaceSignals>(scene);
            SparkFinalFaceSignals face = null; int activeFaces=0;
            foreach(var f in faces) if(f.isActiveAndEnabled) {face=f;activeFaces++;}
            if(activeFaces!=1) face=null;
            if (!EditorUtility.DisplayDialog("SPARK Victory AAA", (old?"Replace the standard V1 victory root with OMEGA V2. Custom V1 child layout will be replaced; scene backup and Undo available. ":"Add one editable OMEGA V2 victory canvas. ")+"Rewards and native state are not changed. Optional Spark face binding: " + (face?face.name:"not automatically assigned"), "Bake", "Cancel")) return;
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Reports","SparkVictoryAAA"); Directory.CreateDirectory(folder);
            string backup = Path.Combine(folder,"MainMenu_before_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".unity.bak");
            File.Copy(Path.Combine(Directory.GetParent(Application.dataPath).FullName,scene.path),backup,false);
            GameObject root = null;
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Bake Victory OMEGA V2");
            try
            {
                root = new GameObject("SPARK Victory OMEGA V2",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(SparkVictoryDirector),typeof(AudioSource));
                var canvas=root.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=3000;
                var scaler=root.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight=.5f;
                var director=root.GetComponent<SparkVictoryDirector>(); director.manager=manager; director.faceSignals=face;
                director.audioSource=root.GetComponent<AudioSource>(); director.audioSource.playOnAwake=false; director.audioSource.loop=false; director.audioSource.spatialBlend=0; director.audioSource.clip=AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath);
                director.playChime=false; // No assumption about the project's audio settings/mixer.
                if(old)
                {
                    director.faceSignals=old.faceSignals?old.faceSignals:face;
                    director.playChime=old.playChime;director.chimeVolume=old.chimeVolume;
                    director.effectsDuration=old.effectsDuration;director.openDuration=old.openDuration;director.closeDuration=old.closeDuration;
                    director.reducedMotion=old.reducedMotion;director.lowEffects=old.lowEffects;director.reactionPriority=old.reactionPriority;
                    if(old.audioSource){director.audioSource.outputAudioMixerGroup=old.audioSource.outputAudioMixerGroup;director.audioSource.clip=old.audioSource.clip;}
                }
                var safe=Rect("SafeArea",root.transform,0,0,1,1); director.safeRoot=safe;
                var visual=Rect("VisibleOnly",safe,0,0,1,1); director.visualRoot=visual.gameObject;
                var burstRect=Rect("Energy burst (non-interactive)",visual,0,0,1,1); director.burst=burstRect.gameObject.AddComponent<SparkVictoryGraphic>(); director.burst.raycastTarget=false;
                var card=Rect("Victory card",visual,.5f,.5f,.5f,.5f); card.sizeDelta=new Vector2(1160,680); director.card=card;
                director.cardGroup=card.gameObject.AddComponent<CanvasGroup>(); director.cardGroup.alpha=0; director.cardGroup.interactable=false; director.cardGroup.blocksRaycasts=false;
                Paint(card,Ink,true);
                Band(card,"Top border",0,.995f,1,1,Cyan);Band(card,"Bottom border",0,0,1,.005f,Cyan);
                Band(card,"Left border",0,0,.003f,1,Cyan);Band(card,"Right border",.997f,0,1,1,Cyan);
                Band(card,"Gold accent",.032f,.977f,.24f,.985f,Gold);Band(card,"Header",.025f,.88f,.975f,.966f,Deep);
                director.levelLabel=Text(card,"Level identifier",.043f,.918f,.74f,.962f,23,Cyan,TextAlignmentOptions.MidlineLeft,true);
                director.stateLabel=Text(card,"Verified state",.043f,.882f,.74f,.918f,19,Gold,TextAlignmentOptions.MidlineLeft,true);
                director.skipButton=ButtonAt(card,"Skip effects",.76f,.898f,.88f,.954f,"SKIP FX",20,Deep,out _);
                director.closeButton=ButtonAt(card,"Close",.895f,.898f,.965f,.954f,"X",28,Deep,out _);
                var ring=Rect("Engineering seal",card,.032f,.46f,.31f,.87f);director.seal=ring.gameObject.AddComponent<SparkVictoryGraphic>();director.seal.sealMode=true;director.seal.raycastTarget=false;
                var sealLabel=Text(card,"Seal caption",.04f,.422f,.30f,.472f,22,Gold,TextAlignmentOptions.Center,true);sealLabel.text="CIRCUIT ACCEPTED";
                director.headline=Text(card,"Headline",.33f,.785f,.963f,.87f,50,Cyan,TextAlignmentOptions.MidlineLeft,true);
                director.titleLabel=Text(card,"Native level name",.33f,.708f,.963f,.785f,32,White,TextAlignmentOptions.MidlineLeft,true);
                Band(card,"Objective block",.33f,.417f,.963f,.697f,Deep);
                var obj=Text(card,"Objective caption",.35f,.643f,.68f,.69f,19,Muted,TextAlignmentOptions.MidlineLeft,true);obj.text="OBJECTIVES SATISFIED";
                director.objectiveLabel=Text(card,"Native count",.70f,.638f,.945f,.69f,28,Gold,TextAlignmentOptions.MidlineRight,true);
                director.objectiveDetails=Text(card,"Native objective details",.35f,.428f,.945f,.633f,24,White,TextAlignmentOptions.TopLeft,false);director.objectiveDetails.enableWordWrapping=false;
                Band(card,"Electrical block",.035f,.257f,.48f,.403f,Deep);
                var metric=Text(card,"Electrical caption",.05f,.35f,.46f,.395f,18,Muted,TextAlignmentOptions.MidlineLeft,true);metric.text="EVALUATED TARGET READINGS";
                director.electricalDetails=Text(card,"Readings",.05f,.302f,.46f,.35f,25,Cyan,TextAlignmentOptions.MidlineLeft,true);
                director.timeLabel=Text(card,"Elapsed",.05f,.267f,.46f,.302f,18,Muted,TextAlignmentOptions.MidlineLeft,false);
                Band(card,"Campaign block",.49f,.257f,.963f,.403f,Deep);
                var progress=Text(card,"Progress caption",.505f,.35f,.945f,.395f,18,Muted,TextAlignmentOptions.MidlineLeft,true);progress.text="NATIVE PROGRESSION";
                director.campaignDetails=Text(card,"Campaign status",.505f,.267f,.945f,.35f,23,White,TextAlignmentOptions.MidlineLeft,false);
                Band(card,"Separator",.035f,.242f,.965f,.245f,new Color32(31,85,104,255));
                director.detailLabel=Text(card,"Native status",.045f,.135f,.955f,.237f,21,Muted,TextAlignmentOptions.MidlineLeft,false);director.detailLabel.enableWordWrapping=true;
                var review=ButtonAt(card,"Return to lab",.035f,.035f,.335f,.125f,"REVIEW CIRCUIT",24,Deep,out _);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(review.onClick,director.Close);
                director.replayButton=ButtonAt(card,"Replay native level",.348f,.035f,.60f,.125f,"REPLAY LEVEL",24,Deep,out _);
                director.nextButton=ButtonAt(card,"Continue native campaign",.615f,.035f,.963f,.125f,"NEXT LEVEL  >",26,new Color32(10,83,103,255),out var nextLabel);director.nextLabel=nextLabel;
                visual.gameObject.SetActive(false);
                Undo.RegisterCreatedObjectUndo(root,"Bake Spark Victory OMEGA V2");
                if(old)Undo.DestroyObjectImmediate(old.gameObject);
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene); Selection.activeGameObject=root;
                Debug.Log("[SparkVictory] BAKED. Review Inspector and save MainMenu manually. Scene backup: " + backup,root);
            }
            catch { Undo.RevertAllDownToGroup(group); if(root) UnityEngine.Object.DestroyImmediate(root); throw; }
        }
        [MenuItem(Menu+"03 Validate saved victory bindings (Read Only)")]
        public static void Validate()
        {
            Scene scene=RequireScene(); var manager=GetManager(scene); var directors=All<SparkVictoryDirector>(scene);
            if(directors.Count!=1) throw new InvalidOperationException("Expected exactly one baked victory director; found "+directors.Count);
            var v=directors[0];
            if(!v.headline || !v.objectiveDetails || !v.electricalDetails || !v.campaignDetails || !v.timeLabel || !v.skipButton || !v.replayButton || v.manager!=manager || !v.safeRoot || !v.card || !v.visualRoot || !v.cardGroup || !v.burst || !v.seal || !v.levelLabel || !v.titleLabel || !v.stateLabel || !v.objectiveLabel || !v.detailLabel || !v.nextLabel || !v.closeButton || !v.nextButton || v.visualRoot.activeSelf || v.burst.raycastTarget || v.seal.raycastTarget || !v.enabled || !v.gameObject.activeInHierarchy || AutoAdvance(manager))
                throw new InvalidOperationException("Invalid victory references, hidden state or native auto-advance policy.");
            foreach(var g in v.GetComponentsInChildren<Graphic>(true)) if(g.raycastTarget && !g.transform.IsChildOf(v.card)) throw new InvalidOperationException("Unexpected raycast target outside victory card: "+g.name);
            Debug.Log("[SparkVictory] VALIDATION PASS: one native observer, hidden UI, no full-screen raycast graphics, no auto-advance conflict. Face="+(v.faceSignals? v.faceSignals.name:"unassigned")+"; chime="+(v.audioSource&&v.audioSource.clip?"available":"missing"),v);
        }
        [MenuItem(Menu+"04 Preview standard (Play Mode)")]
        public static void PreviewPlay(){Preview(0);}
        [MenuItem(Menu+"05 Preview chapter (Play Mode)")] public static void PreviewChapter(){Preview(1);}
        [MenuItem(Menu+"06 Preview campaign (Play Mode)")] public static void PreviewCampaign(){Preview(2);}
        static void Preview(int tier)
        {
            if(!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
            var directors=All<SparkVictoryDirector>(SceneManager.GetActiveScene());
            if(directors.Count!=1) throw new InvalidOperationException("Expected one victory director in the active scene.");
            directors[0].PreviewTier(tier);
        }
        static RectTransform Rect(string name,Transform parent,float x0,float y0,float x1,float y1)
        {
            var go=new GameObject(name,typeof(RectTransform)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false); r.anchorMin=new Vector2(x0,y0); r.anchorMax=new Vector2(x1,y1); r.offsetMin=Vector2.zero; r.offsetMax=Vector2.zero; r.pivot=new Vector2(.5f,.5f); return r;
        }
        static Image Paint(RectTransform rect,Color color,bool raycast=false)
        { var i=rect.gameObject.AddComponent<Image>(); i.color=color; i.raycastTarget=raycast; return i; }
        static void Band(Transform parent,string name,float x0,float y0,float x1,float y1,Color color)
        { Paint(Rect(name,parent,x0,y0,x1,y1),color); }
        static TMP_Text Text(Transform parent,string name,float x0,float y0,float x1,float y1,float size,Color color,TextAlignmentOptions alignment,bool bold)
        {
            var t=Rect(name,parent,x0,y0,x1,y1).gameObject.AddComponent<TextMeshProUGUI>(); t.font=font; t.fontSize=size; t.enableAutoSizing=true; t.fontSizeMin=size*.66f; t.fontSizeMax=size; t.color=color; t.alignment=alignment; t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal; t.raycastTarget=false; t.richText=false; t.enableWordWrapping=false; t.overflowMode=TextOverflowModes.Ellipsis; return t;
        }
        static Button ButtonAt(Transform parent,string name,float x0,float y0,float x1,float y1,string caption,float fontSize,Color color,out TMP_Text label)
        {
            var r=Rect(name,parent,x0,y0,x1,y1); var image=Paint(r,color,true); var button=r.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            var colors=button.colors; colors.normalColor=Color.white; colors.highlightedColor=new Color(1.2f,1.2f,1.2f,1); colors.pressedColor=new Color(.75f,.9f,.95f,1); colors.disabledColor=new Color(.5f,.55f,.6f,.65f); colors.fadeDuration=.09f; button.colors=colors;
            label=Text(r,"Label",.035f,.06f,.965f,.94f,fontSize,White,TextAlignmentOptions.Center,true); label.text=caption; return button;
        }
    }
}
