using System;
using System.Collections;
using System.Linq;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Cameras;
using ProjectSpark.Diagnostics;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UI;
using ProjectSpark.UI.VisualTeaching;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace ProjectSpark.UIManagement
{
    // MainMenu's existing panels remain responsible for their own feature data.
    // This adapter routes native Show/Hide actions through the shared manager.
    [DisallowMultipleComponent]
    public sealed class SparkMainMenuPanelBindings : MonoBehaviour
    {
        private const string Tools="ProjectSparkUI/Main_HUD/HUD-Panel /";
        private SparkUIManager manager;
        private LevelGamePlayManager levels;
        private SparkUIMonitorDashboard dashboard;
        private string levelControlsId;
        private Coroutine pendingControls;
        private SparkWireListUI specialWire;
        private SparkShelfDragHandler specialShelf;
        private ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureCohortConfig specialCohort;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded-=Attach;
            SceneManager.sceneLoaded+=Attach;
            Attach(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void Attach(Scene scene, LoadSceneMode mode)
        {
            if(scene.name!="MainMenu") return;
            var core=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<SparkUIManager>(true))
                .FirstOrDefault();
            if(core && !core.GetComponent<SparkMainMenuPanelBindings>())
                core.gameObject.AddComponent<SparkMainMenuPanelBindings>();
        }

        private IEnumerator Start()
        {
            // The wire list, AI and diagnostics generate their visuals on startup.
            yield return null;
            manager=GetComponent<SparkUIManager>();
            dashboard=Find<SparkUIMonitorDashboard>();
            levels=Find<LevelGamePlayManager>();
            if(!manager || !dashboard)yield break;

            var workshop=Node("ProjectSparkUI/MonitorScreen canvas");
            var computer=Node("ProjectSparkUI/MonitorScreen canvas/Motitor Parent");
            var monitorCanvas = workshop ? workshop.GetComponent<Canvas>() : null;
            var camera=Find<SparkGameCameraRig>();
            var liveCoach=Find<SparkTutorialCircuitAwareness>();
            var wallDisplays=gameObject.AddComponent<SparkWorkshopWallDisplays>();
            var room=Node("PS_PRO_GAME_ROOM");
            bool wallsMounted=wallDisplays.Mount(room ? room.transform : null,camera);
            if(wallsMounted)
                wallDisplays.Connect(dashboard,manager,monitorCanvas,computer ? computer.transform as RectTransform : null,liveCoach);
            else
            {
                dashboard.AttachToWorkshopMonitor(monitorCanvas);
                RegisterObject("workshop","Workshop Computer",SparkUILayer.Main,computer,"workshop");
            }

            var wires=Find<SparkWireListUI>();
            var wirePanel=wires && wires.GesturePilotEnabled && wires.GestureVisual
                ? wires.GestureVisual.gameObject : Node("ProjectSpark Wire Manager UI/Wire Registry Panel");
            if(wires && wirePanel)
            {
                Native("wires","Wire Manager",SparkUILayer.Tool,visible=>{if(visible)wires.Show();else wires.Hide();},
                    ()=>wirePanel && wirePanel.activeSelf);
                TopRight(wirePanel,24f,88f,410f);
                if(wires.GesturePilotEnabled)
                    ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.Bind(
                        wires.GestureVisual, "wires", manager, wires,
                        Find<SparkShelfDragHandler>(), wires.GesturePilotMinimizeVerified);
            }

            var meter=Find<SparkVirtualMultimeter>();
            if(meter)
            {
                Native("meter","Virtual Multimeter",SparkUILayer.Tool,visible=>{if(visible)meter.ShowExpanded();else meter.Hide();},
                    ()=>meter && meter.CurrentDrawerMode!=SparkVirtualMultimeter.DrawerMode.Hidden);
                MaskLauncher(Child(meter.transform,"OpenMultimeter","OpenButton","DrawerTab","DrawerToggle","MeterDrawerTab"));
                MaskMeterLaunchers(meter.transform);
            }

            var faults=Find<SparkWorkbenchFaultInspector>();
            if(faults)
            {
                Native("faults","Fault Inspector",SparkUILayer.Tool,visible=>{if(visible)faults.Show();else faults.Hide();},
                    ()=>faults && faults.Expanded);
                TopRight(Node("SparkWorkbenchFaultInspectorCanvas/ExpandedPanel"),24f,88f,398f);
                MaskLauncher(Node("SparkWorkbenchFaultInspectorCanvas/CollapsedTab"));
            }

            var telemetry=Node("SparkAIVisualTeachingCanvas/LiveElectricalTelemetryCard");
            RegisterObject("telemetry","Live Electrical Telemetry",SparkUILayer.Tool,telemetry,"workshop");
            TopRight(telemetry,24f,88f,386f);

            var voltage=Find<SparkVoltageDrawer>();
            var voltageRoot=Node("Spark_VoltageMonitor_Canvas");
            if(voltage && voltageRoot && voltageRoot.TryGetComponent<Canvas>(out var voltageCanvas))
            {
                Native("voltage","Voltage Monitor",SparkUILayer.Tool,visible=>
                {
                    voltageCanvas.enabled=visible;
                    if(voltageRoot.TryGetComponent<GraphicRaycaster>(out var raycaster))raycaster.enabled=visible;
                    if(visible)voltage.Open();else voltage.Close();
                },()=>voltage && voltage.IsOpen);
            }
            MaskLauncher(Node("Spark_VoltageMonitor_Canvas/VoltageMonitor_Panel/VoltageDrawer_ToggleTab"));

            var experiments=Find<SparkCircuitExperimentLab>();
            var experimentWindow=Node("SparkCircuitExperimentLabCanvas/ExperimentWindow");
            if(experiments && experimentWindow)
                Native("experiments","Circuit Experiment Lab",SparkUILayer.Tool,visible=>{if(visible)experiments.Show();else experiments.Hide();},
                    ()=>experimentWindow && experimentWindow.activeSelf);

            MaskLauncher(Node("SparkCircuitExperimentLabCanvas/OpenExperimentLab"));
            var assistant=Find<SparkAIUnifiedAssistant>();
            if(assistant)assistant.ArrangeWorkshopPanel();
            var executives = FindObjectsByType<SparkProExecutive>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var spark = executives.Length == 1 ? executives[0] : null;
            if (executives.Length > 1)
                Debug.LogWarning("[Spark Live] Multiple active executives found. Resolve the scene bindings.", this);
            if(assistant && !spark)
                Native("assistant","Ask Spark",SparkUILayer.Main,visible=>{if(visible)assistant.Show();else assistant.Hide();},
                    ()=>assistant && assistant.PanelVisible);

            if(liveCoach)
                Native("live-coach","Live Circuit Coach",SparkUILayer.Overlay,liveCoach.SetPanelOpen,
                    ()=>liveCoach && liveCoach.PanelVisible);
            var quickAI=Node("ProjectSpark_Gameplay/Spark AI/Canvas/AI Question Panel");
            RegisterObject("quick-ai","Quick AI Question",SparkUILayer.Overlay,quickAI,"workshop");
            TopRight(quickAI,24f,88f,580f);
            var learning=Find<SparkAILearningPanel>();
            var learningCanvas=learning ? learning.GetComponent<Canvas>() : null;
            if(learning && learningCanvas)
                Native("learning","Learning Library",SparkUILayer.Main,visible=>
                {
                    learningCanvas.enabled=visible;
                    if(learning.TryGetComponent<GraphicRaycaster>(out var raycaster))raycaster.enabled=visible;
                    if(visible)learning.ShowDetailed();else learning.HideDrawer();
                },()=>learning && learningCanvas.isActiveAndEnabled &&
                    learning.CurrentMode!=SparkAILearningPanel.DrawerMode.Hidden);

            var teaching=Find<SparkVisualTeachingManager>();
            if(teaching)
                Native("whiteboard","Teaching Whiteboard",SparkUILayer.Main,visible=>
                {
                    if(visible){teaching.ViewWhiteboard();teaching.OpenPanel();}
                    else teaching.ClosePanel();
                },()=>teaching && teaching.PanelOpen);
            var shop=Find<ProjectSparkShopRuntime>();
            var shopBackdrop=shop ? Child(shop.transform,"Backdrop") : null;
            if(shop && shopBackdrop)
                Native("shop","Component Shop",SparkUILayer.Main,visible=>{if(visible)shop.Show();else shop.Hide();},
                    ()=>shopBackdrop && shopBackdrop.activeInHierarchy);

            var inventory=Find<ProjectSparkInventoryPanel>();
            var inventoryBackdrop=inventory ? Child(inventory.transform,"Backdrop") : null;
            if(inventory && inventoryBackdrop)
                Native("inventory","Inventory",SparkUILayer.Main,visible=>{if(visible)inventory.Show();else inventory.Hide();},
                    ()=>inventoryBackdrop && inventoryBackdrop.activeInHierarchy);

            RegisterCanvas("bench-display","Bench Display",SparkUILayer.HUD,Node("ProjectSparkUI/Disply_Canvas"));
            if(Find<SparkShelfRemovePrompt>())dashboard.RegisterRecyclingHelp();

            RegisterObject("tools","Workshop Tool Rail",SparkUILayer.HUD,Node(Tools+"Tools-Panel"));
            var measurement=Node(Tools+"MeasurementHUD");
            if(measurement)
                Native("measurement","Geometry Measurement",SparkUILayer.Tool,visible=>
                {
                    measurement.SetActive(visible);
                    if(visible && !ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.OwnsGeometry(measurement.transform as RectTransform))
                        TopRight(measurement,24f,88f,240f);
                },()=>measurement && measurement.activeInHierarchy);
            if(measurement && measurement.TryGetComponent<Animator>(out var measurementSlide))measurementSlide.enabled=false;
            if(measurement)
            {
                var root=(RectTransform)measurement.transform;
                root.sizeDelta=new Vector2(240,400);
                var buttons=measurement.GetComponentsInChildren<Button>(true);
                for(int i=0;i<buttons.Length;i++)
                {
                    var rect=(RectTransform)buttons[i].transform;
                    rect.SetParent(root,false);
                    rect.anchorMin=rect.anchorMax=new Vector2(0,1);
                    rect.pivot=new Vector2(0,1);
                    rect.anchoredPosition3D=new Vector3(0,-i*74,0);
                    rect.sizeDelta=new Vector2(62,62);
                    rect.localScale=Vector3.one;
                    var labelObject=new GameObject("Tool label",typeof(RectTransform),typeof(Text));
                    var label=labelObject.GetComponent<Text>();
                    label.rectTransform.SetParent(rect,false);
                    label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(1,.5f);
                    label.rectTransform.pivot=new Vector2(0,.5f);
                    label.rectTransform.anchoredPosition=new Vector2(12,0);
                    label.rectTransform.sizeDelta=new Vector2(155,50);
                    label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    label.fontSize=17;
                    label.color=new Color(.8f,.95f,1f);
                    label.text=buttons[i].name.Replace("Button","").Trim();
                    label.alignment=TextAnchor.MiddleLeft;
                    label.raycastTarget=false;
                }
                TopRight(measurement,24f,88f,240f);
            }
            RegisterObject("view-tools","View and Inspection Tools",SparkUILayer.Tool,Node(Tools+"HUD_ViewControls"),"workshop");

            if(camera)
                Native("camera","Camera Views",SparkUILayer.HUD,visible=>camera.ViewControlsVisible=visible,
                    ()=>camera && camera.ViewControlsVisible,"");

            var diagnostics=Find<SparkAdvancedDiagnostics>();
            if(diagnostics)
                Native("diagnostics","Advanced Diagnostics",SparkUILayer.System,visible=>diagnostics.PanelVisible=visible,
                    ()=>diagnostics && diagnostics.PanelVisible,"workshop",true);

            var tutorial=Find<ProjectSparkTutorialHub>();
            if(tutorial)
                Native("tutorial","Tutorial and Objectives",SparkUILayer.Main,visible=>tutorial.SetOpen(visible),
                    ()=>tutorial && tutorial.DrawerOpen);

            var shopDrawer=Find<ProjectSparkShopHUDDrawer>();
            if(shopDrawer)
                Native("shop-quick","Shop Quick Access",SparkUILayer.Tool,visible=>shopDrawer.SetOpen(visible),
                    ()=>shopDrawer && shopDrawer.DrawerOpen);

            var fullTools=Find<ProjectSparkThreeModeToolsPanel>();
            if(fullTools)
            {
                var details = Find<SparkLevelDetailsButton>();
                fullTools.AddPanelShortcut("Wire Manager", () => manager.Toggle("wires"), manager.Find("wires"), () => manager.Find("wires") && manager.Find("wires").IsVisible);
                fullTools.AddPanelShortcut("Fault Inspector", () => manager.Toggle("faults"), manager.Find("faults"), () => manager.Find("faults") && manager.Find("faults").IsVisible);
                fullTools.AddPanelShortcut("Shop Quick Access", () => manager.Toggle("shop-quick"), manager.Find("shop-quick"), () => manager.Find("shop-quick") && manager.Find("shop-quick").IsVisible);
                fullTools.AddPanelShortcut("Teaching Whiteboard", () => manager.Toggle("whiteboard"), manager.Find("whiteboard"), () => manager.Find("whiteboard") && manager.Find("whiteboard").IsVisible);
                fullTools.AddPanelShortcut("Tutorial", () => manager.Toggle("tutorial"), manager.Find("tutorial"), () => manager.Find("tutorial") && manager.Find("tutorial").IsVisible);
                fullTools.AddPanelShortcut("Objectives", () => details.ToggleDetails(), details, () => details && details.IsDetailsOpen());
                var mission = Find<SparkEngineeringMissionAdvisorPanel>();
                fullTools.AddPanelShortcut("Spark Mission", () => mission.SetExpanded(!mission.IsExpanded), mission, () => mission && mission.IsExpanded);
                if (mission) mission.SetUnifiedLauncher(true);
                var drawerPanel = manager.Find("SparkThreeModeTools");
                if (drawerPanel)
                {
                    drawerPanel.BindNative("SparkThreeModeTools", "Workshop Quick Access", SparkUILayer.HUD,
                        "", false, visible =>
                        {
                            if (visible) fullTools.ShowQuickAccess();
                            else fullTools.HideDrawer();
                        }, () => fullTools.isActiveAndEnabled);
                    drawerPanel.AlwaysVisible = true;
                    manager.Open(drawerPanel.Id);
                }
                else fullTools.ShowQuickAccess();
            }

            var assessment=Find<SparkAILearningPathAssessment>();
            if (spark)
            {
                spark.BindSession(levels, assessment);
                SparkProLivePanel.Install(spark, manager, fullTools != null);
                if (assistant && manager.Find(SparkProLivePanel.PanelId))
                {
                    assistant.Hide();
                    assistant.SetLiveLauncher(() => manager.Toggle(SparkProLivePanel.PanelId));
                }
            }
            if (fullTools) fullTools.AddPanelShortcut("Spark Live", () => manager.Toggle(SparkProLivePanel.PanelId), manager.Find(SparkProLivePanel.PanelId), () => manager.Find(SparkProLivePanel.PanelId) && manager.Find(SparkProLivePanel.PanelId).IsVisible);
            if(assessment)
                BindExisting("SparkAIAssessmentCanvas","Learning Assessments",SparkUILayer.Main,
                    visible=>{if(visible)assessment.Show();else assessment.Hide();},
                    ()=>assessment && assessment.PanelVisible);
         //  MaskLauncher(Node(Tools+"SparkThreeModeTools/ModeToggle"));
            MaskLauncher(Node("ProjectSparkUI/Main_HUD/ShopQuickAccess/DrawerToggle"));
            MaskLauncher(Node("ProjectSparkUI/Main_HUD/TutorialHubRoot/Drawer/DrawerToggle"));
            MaskLauncher(Node("SparkAIVisualTeachingCanvas/OpenVisualTeacherButton"));
            MaskLauncher(Node("SparkAIVisualTeachingCanvas/SparkAdaptiveExplanationRoot/SparkAINaturalExplanationRoot/AskAILauncher"));
            MaskLauncher(Node(Tools+"Level-7"));
            MaskLauncher(Node("ProjectSparkUI/Main_HUD/LOGO"));
            MaskLauncher(Node("ProjectSparkUI/Main_HUD/battery"));

            var next=Node("ProjectSparkUI/Main_HUD/Next");
            var previous=Node("ProjectSparkUI/Main_HUD/previouse");
            TopRight(next,28f,86f,58f);
            TopRight(previous,94f,86f,58f);
            if(next && previous)
                Native("levels","Level Navigation",SparkUILayer.HUD,visible=>{next.SetActive(visible);previous.SetActive(visible);},
                    ()=>next && previous && (next.activeSelf || previous.activeSelf),"");

            if(levels)
            {
                levels.LevelStarted+=ScheduleLevelControls;
                ScheduleLevelControls(levels.ActiveLevel);
            }
            dashboard.AttachCampaign(levels, Find<SparkCampaignPanel>());
            dashboard.SetVisible(!wallsMounted);

            // Only opt-in cohort; tested Wire Manager binding above remains unchanged.
            var cohort=wires ? wires.GetComponent<ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureCohortConfig>() : null;
            if(wires && wires.GesturePilotEnabled && cohort && cohort.enabled)
            {
                var shelf=Find<SparkShelfDragHandler>();
                // Exact workshop routes; no generic HUD traversal or extra chrome.
                var quickOwner=quickAI ? quickAI.GetComponent<ProjectSpark.AI.SparkAIQuestionUI>() : null;
                if(quickOwner && FindObjectsByType<ProjectSpark.AI.SparkAIQuestionUI>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length==1)
                    BindReviewedWorkshop(wires,shelf,"quick-ai","quick-ai",
                        "ProjectSpark_Gameplay/Spark AI/Canvas/AI Question Panel",quickAI,()=>quickOwner && quickOwner.isActiveAndEnabled,0);
                if(measurement && measurement.GetComponent<ProjectSpark.HolographicViewer.HolographicMeasurementInput>())
                    BindReviewedWorkshop(wires,shelf,"measurement","measurement",Tools+"MeasurementHUD",measurement,
                        ()=>measurement && measurement.activeInHierarchy,1);
                var viewTools=Node(Tools+"HUD_ViewControls");
                if(viewTools)
                    BindReviewedWorkshop(wires,shelf,"view-tools","view-tools",Tools+"HUD_ViewControls",viewTools,
                        ()=>viewTools && viewTools.activeInHierarchy,2);
                var wirePopups=FindObjectsByType<SparkWireControllerPopup>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                var wirePopup=wirePopups.Length==1 ? wirePopups[0] : null;
                if(wirePopup && wirePopup.GesturePopupVisual)
                    BindReviewedWorkshop(wires,shelf,"wire-controls","",Tools+"WireController",wirePopup.GesturePopupVisual,
                        ()=>wirePopup && wirePopup.isActiveAndEnabled && wirePopup.GesturePopupVisual && wirePopup.GesturePopupVisual.activeInHierarchy,0);
                specialWire=wires; specialShelf=shelf; specialCohort=cohort;
                BindSpecializedCards();
                SparkEngineeringControlPanel.GestureVisualReady+=OnEngineeringVisual;
                SparkEngineeringDevicePanel.GestureVisualReady+=OnDeviceVisual;
                // Also bind visuals which were built before MainMenu registration.
                var engineering=Find<SparkEngineeringControlPanel>();
                if(engineering && engineering.GestureCardVisual)OnEngineeringVisual(engineering);
                var devices=Find<SparkEngineeringDevicePanel>();
                if(devices && devices.GestureCardVisual)OnDeviceVisual(devices);
                BindReviewedCommerce(wires,shelf,"component-shop","shop",shop,
                    shop?shop.GestureVisual:null,"ProjectSparkUI/ProjectSparkShopPanel/Backdrop/ShopWindow",
                    ()=>shop && shop.GestureNativeReady,()=>shop && shop.GestureInputReady);
                BindReviewedCommerce(wires,shelf,"inventory","inventory",inventory,
                    inventory?inventory.GestureVisual:null,"ProjectSparkUI/ProjectSparkInventoryPanel/Backdrop/InventoryWindow",
                    ()=>inventory && inventory.GestureNativeReady);
                BindReviewedCommerce(wires,shelf,"learning","learning",learning,
                    learning?learning.GestureVisual:null,"AILearningPanel/DetailedDrawer",
                    ()=>learning && learning.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"voltage","voltage",voltage?voltage.GestureVisual:null,()=>voltage && voltage.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"meter","meter",meter?meter.GestureVisual:null,()=>meter && meter.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"faults","faults",faults?faults.GestureVisual:null,()=>faults && faults.isActiveAndEnabled && faults.Expanded);
                if(faults && faults.GestureVisual && UniqueSceneNode("SparkWorkbenchFaultInspectorCanvas/ExpandedPanel")==faults.GestureVisual.gameObject &&
                    faults.GestureVisual.GetComponent<ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow>() &&
                    faults.GestureVisual.TryGetComponent<Image>(out var faultSurface) && faultSurface.enabled && faultSurface.color.a>0f)
                    faultSurface.raycastTarget=true;
                BindCohort(cohort,wires,shelf,"tutorial","tutorial",tutorial?tutorial.GestureVisual:null,()=>tutorial && tutorial.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"shop-quick","shop-quick",shopDrawer?shopDrawer.GestureVisual:null,()=>shopDrawer && shopDrawer.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"whiteboard","whiteboard",teaching?teaching.GestureVisual:null,()=>teaching && teaching.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"three-tools","",fullTools?fullTools.GestureVisual:null,()=>fullTools && fullTools.GestureNativeReady);
                BindCohort(cohort,wires,shelf,"telemetry","telemetry",telemetry?telemetry.transform as RectTransform:null,()=>telemetry && telemetry.activeInHierarchy);
                BindCohort(cohort,wires,shelf,"experiments","experiments",experiments?experiments.GestureVisual:null,()=>experiments && experiments.isActiveAndEnabled && experiments.GestureVisual && experiments.GestureVisual.gameObject.activeInHierarchy);
                var readinessOwners=FindObjectsByType<SparkEngineeringMissionAdvisorPanel>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                var readyPanel=readinessOwners.Length==1?readinessOwners[0]:null;
                BindCohort(cohort,wires,shelf,"level-readiness","",readyPanel?readyPanel.GestureVisual:null,()=>readyPanel && readyPanel.GestureNativeReady);
                // Optional rail goes last. A surface-specific failure must never stop other registrations.
                try { BindNarrowToolRail(); }
                catch(Exception e){Debug.LogWarning("[Gesture Specialized] SKIP tools: "+e.Message,this);}
            }
        }

        private bool SpecialEnabled => isActiveAndEnabled && manager && specialWire &&
            specialWire.GesturePilotEnabled && specialCohort && specialCohort.enabled &&
            SceneManager.GetActiveScene().name=="MainMenu";

        private void BindSpecializedCards()
        {
            var guided=Find<SparkAIGuidedLearningPaths>();
            if(guided)BindSpecialCard(guided,guided.GestureCardVisual,"guided-paths","",
                "SparkAIVisualTeachingCanvas/SparkAIGuidedLearningPathsRoot/GuidedPathsCard",true);
            var coach=Find<SparkAILearningCoach>();
            if(coach)BindSpecialCard(coach,coach.GestureCardVisual,"learning-coach","",
                "SparkAIVisualTeachingCanvas/SparkAILearningCoachRoot/LearningCoachCard",true);
            var hub=Find<SparkAIUnifiedTutorialHub>();
            if(hub)BindSpecialCard(hub,hub.GestureCardVisual,"unified-tutorial","",
                "SparkAIVisualTeachingCanvas/SparkAIUnifiedTutorialHubRoot/UnifiedTutorialHubCard",true);
            var assess=Find<SparkAILearningPathAssessment>();
            if(assess)BindSpecialCard(assess,assess.GestureCardVisual,"assessment","SparkAIAssessmentCanvas",
                "SparkAIAssessmentCanvas/SparkAILearningPathAssessmentRoot/AssessmentPanel",true);
        }

        private void OnEngineeringVisual(SparkEngineeringControlPanel owner)
        {
            if(!SpecialEnabled || !owner)return;
            try { BindSpecialCard(owner,owner.GestureCardVisual,"engineering","",
                "SparkEngineeringV14_Overlay/SafeArea/SparkEngineering_ControlPanel",false,
                ()=>owner && owner.IsExpanded); }
            catch(Exception e){Debug.LogWarning("[Gesture Specialized] Auto Draw left native: "+e.Message,this);}
        }

        private void OnDeviceVisual(SparkEngineeringDevicePanel owner)
        {
            if(!SpecialEnabled || !owner)return;
            try { BindSpecialCard(owner,owner.GestureCardVisual,"device-operator","",
                "SPARK_DeviceOperatorV16_Canvas/DeviceOperatorDrawer",false); }
            catch(Exception e){Debug.LogWarning("[Gesture Specialized] Device Operator left native: "+e.Message,this);}
        }

        private void BindSpecialCard<T>(T owner,GameObject visual,string key,string nativeId,string path,
            bool requireChild,Func<bool> extraReady=null) where T:MonoBehaviour
        {
            if(!SpecialEnabled || !owner || !visual)return;
            var owners=FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(owners.Length!=1 || owners[0]!=owner || (requireChild && !visual.transform.IsChildOf(owner.transform)))
            {Debug.LogWarning("[Gesture Specialized] SKIP "+key+": owner not unique or visual moved.",this);return;}
            // BindReviewedWorkshop also checks exact path, positive geometry, controls and native Image.
            BindReviewedWorkshop(specialWire,specialShelf,key,nativeId,path,visual,
                ()=>SpecialEnabled && owner && owner.isActiveAndEnabled && visual &&
                    visual.activeInHierarchy && (extraReady==null || extraReady()),0);
        }

        private void BindNarrowToolRail()
        {
            // The parent's saved bounds are 1049 x 172, the actual vertical rail child is ~94 x 957.
            // Bind only the child; its VerticalLayoutGroup owns its buttons, not the child itself.
            var nativeRoot=UniqueSceneNode(Tools+"Tools-Panel");
            var visual=UniqueSceneNode(Tools+"Tools-Panel/BG");
            var rect=visual ? visual.transform as RectTransform : null;
            var surface=visual ? visual.GetComponent<Image>() : null;
            if(!SpecialEnabled || !nativeRoot || !rect || rect.parent!=nativeRoot.transform ||
                !surface || surface.enabled || surface.raycastTarget ||
                !rect.GetComponent<VerticalLayoutGroup>() || rect.GetComponent<ContentSizeFitter>() ||
                rect.GetComponent<Selectable>() || rect.GetComponent<Animator>() ||
                rect.rect.width<80f || rect.rect.width>110f || rect.rect.height<850f || rect.rect.height>1050f ||
                nativeRoot.GetComponentsInChildren<Button>(true).Any(b=>!b.transform.IsChildOf(rect) && b.gameObject.activeInHierarchy))
            {Debug.LogWarning("[Gesture Specialized] SKIP tools: narrow rail geometry changed.",this);return;}
            // Rectangle hit testing is already the default. Never write the alpha threshold:
            // UGUI rejects even a zero assignment on some unreadable/compressed native sprites.
            if(surface.alphaHitTestMinimumThreshold>0f)
            {Debug.LogWarning("[Gesture Specialized] SKIP tools: native image uses per-pixel hit testing.",this);return;}
            if(rect.GetComponent<ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow>())return;

            // Prepare the existing invisible surface first; roll back if binding is refused or throws.
            // No sprite replacement, texture read, import setting change, or new raycast object.
            var oldMaterial=surface.material;
            var oldColor=surface.color;
            var oldCull=surface.canvasRenderer.cullTransparentMesh;
            var oldRaycast=surface.raycastTarget;
            var oldEnabled=surface.enabled;
            bool bound=false;
            try
            {
                surface.material=null;
                surface.color=Color.clear;
                surface.canvasRenderer.cullTransparentMesh=false;
                surface.raycastTarget=true;
                surface.enabled=true;
                bound=ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.BindNative(rect,"tools","tools",manager,specialWire,
                    specialShelf,()=>SpecialEnabled && nativeRoot && nativeRoot.activeInHierarchy && visual && visual.activeInHierarchy,false);
                if(!bound)
                    Debug.LogWarning("[Gesture Specialized] SKIP tools: native bind refused.",this);
            }
            finally
            {
                if(!bound)
                {
                    // A failed bind may have added its runtime component before throwing.
                    var partial=rect.GetComponent<ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow>();
                    if(partial){partial.enabled=false;Destroy(partial);}
                    if(surface)
                    {
                        surface.enabled=oldEnabled;
                        surface.raycastTarget=oldRaycast;
                        surface.color=oldColor;
                        surface.material=oldMaterial;
                        surface.canvasRenderer.cullTransparentMesh=oldCull;
                    }
                }
            }
            if(bound)Debug.Log("[Gesture Specialized] Bound narrow tools rail",this);
        }

        // Surface modes: 0 = existing visible root Image, 1 = bounded transparent measurement surface,
        // 2 = existing view-tool backgrounds only (do not block the empty space between sections).
        private void BindReviewedWorkshop(SparkWireListUI wires,SparkShelfDragHandler shelf,string key,string nativeId,
            string path,GameObject visual,Func<bool> ready,int surfaceMode)
        {
            var rect=visual ? visual.transform as RectTransform : null;
            if(!rect || UniqueSceneNode(path)!=visual || rect.GetComponent<Canvas>() ||
                rect.GetComponent<Selectable>() || rect.GetComponent<ScrollRect>() ||
                rect.GetComponent<UnityEngine.EventSystems.EventTrigger>() ||
                rect.GetComponent<LayoutGroup>() || rect.GetComponent<ContentSizeFitter>() ||
                (rect.GetComponent<Animator>() && rect.GetComponent<Animator>().enabled))
            {Debug.LogWarning("[Gesture Workshop] SKIP "+key+": visual or geometry changed.",this);return;}
            var surface=rect.GetComponent<Image>();
            Image[] sections=null;
            if(surfaceMode==0 && (!surface || !surface.enabled || surface.color.a<=0f))
            {Debug.LogWarning("[Gesture Workshop] SKIP "+key+": no visible root surface.",this);return;}
            if(surfaceMode==1 && (rect.GetComponent<Graphic>() || Mathf.Abs(rect.rect.width-240f)>.5f || Mathf.Abs(rect.rect.height-400f)>.5f))
            {Debug.LogWarning("[Gesture Workshop] SKIP "+key+": measurement bounds changed.",this);return;}
            if(surfaceMode==2)
            {
                sections=new[]{"Top_Buttons/bg","buttons-p2/bg","buttons-p3/bg"}
                    .Select(p=>UniqueSceneNode(path+"/"+p))
                    .Where(x=>x).Select(x=>x.GetComponent<Image>())
                    .Where(x=>x && x.enabled && x.color.a>0f && !x.GetComponent<Selectable>()).ToArray();
                if(sections.Length==0)
                {Debug.LogWarning("[Gesture Workshop] SKIP "+key+": no reviewed section surface.",this);return;}
            }
            if(!ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.BindNative(rect,key,nativeId,manager,wires,shelf,ready,false))
            {Debug.LogWarning("[Gesture Workshop] SKIP "+key+": native bind refused.",this);return;}
            if(surfaceMode==0)surface.raycastTarget=true;
            if(surfaceMode==1)
            {
                // A runtime Image only on the reviewed 240 x 400 tool body. No visual or extra button.
                surface=visual.AddComponent<Image>();
                surface.color=Color.clear;
                surface.canvasRenderer.cullTransparentMesh=false;
                surface.raycastTarget=true;
            }
            if(sections!=null)foreach(var image in sections)image.raycastTarget=true;
            if(key=="quick-ai")
            {
                var input=UniqueSceneNode(path+"/Ask InputField (TMP)");
                var field=input ? input.GetComponent<TMPro.TMP_InputField>() : null;
                if(field && field.targetGraphic && field.targetGraphic.gameObject==input)
                    field.targetGraphic.raycastTarget=true;
            }
            Debug.Log("[Gesture Workshop] Bound "+key,this);
        }

        private static GameObject UniqueSceneNode(string path)
        {
            var parts=path.Split('/');
            var roots=SceneManager.GetActiveScene().GetRootGameObjects().Where(x=>x.name==parts[0]).ToArray();
            if(roots.Length!=1)return null;
            var current=roots[0].transform;
            for(int i=1;i<parts.Length;i++)
            {
                Transform found=null;
                for(int j=0;j<current.childCount;j++)
                {
                    var child=current.GetChild(j);
                    if(child.name!=parts[i])continue;
                    if(found)return null;
                    found=child;
                }
                if(!found)return null;
                current=found;
            }
            return current.gameObject;
        }

        // These three exact owner/visual routes were audited in the exported scene
        // and prefab sources. The existing enabled cohort is the opt-in. No scene edit.
        private void BindReviewedCommerce<T>(SparkWireListUI wire,SparkShelfDragHandler shelf,
            string key,string nativeId,T nativeOwner,RectTransform rect,string exactPath,
            Func<bool> visibleAndStable,Func<bool> inputReady=null) where T:MonoBehaviour
        {
            var owners=FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(!nativeOwner || owners.Length!=1 || owners[0]!=nativeOwner)
            {Debug.LogWarning("[Gesture Commerce] SKIP "+key+": expected one native owner; found "+owners.Length+".",this);return;}
            if(!rect || UniqueSceneNode(exactPath)!=rect.gameObject || !rect.IsChildOf(nativeOwner.transform))
            {Debug.LogWarning("[Gesture Commerce] SKIP "+key+": expected unique native visual at "+exactPath+".",this);return;}
            if(!rect.TryGetComponent<Image>(out var surface) || !surface.enabled || !surface.raycastTarget ||
                rect.GetComponent<Canvas>() || (rect.GetComponent<Animator>() && rect.GetComponent<Animator>().enabled))
            {Debug.LogWarning("[Gesture Commerce] SKIP "+key+": background raycast or native geometry review failed.",this);return;}
            // Do not take ownership of any nested live gesture window or layout-owned rect.
            // BindNative also checks legacy adapters, clipping, rotation, scale and manager route.
            if(!ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.BindNative(rect,key,nativeId,manager,
                wire,shelf,visibleAndStable,false,inputReady))
                Debug.LogWarning("[Gesture Commerce] SKIP "+key+": native bind refused.",this);
            else Debug.Log("[Gesture Commerce] Bound "+key,this);
        }

        private void BindCohort(ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureCohortConfig cohort,
            SparkWireListUI wire,SparkShelfDragHandler shelf,string key,string nativeId,RectTransform rect,Func<bool> visibleAndStable)
        {
            if(!cohort.Allows(key,rect)){Debug.LogWarning("[Gesture Cohort] Not reviewed or visual changed: "+key,this);return;}
            bool success=ProjectSpark.AdaptiveUI.GesturePilot.SparkGestureWindow.BindNative(rect,key,nativeId,manager,wire,shelf,visibleAndStable,cohort.MinimizeAllowed(key,rect));
            if(!success)Debug.LogWarning("[Gesture Cohort] Native visual unavailable or conflicting: "+key,this);
        }

        private void ScheduleLevelControls(SparkLevelDefinition definition)
        {
            if(pendingControls!=null)StopCoroutine(pendingControls);
            pendingControls=StartCoroutine(BindLevelControls());
        }

        private IEnumerator BindLevelControls()
        {
            yield return null;
            yield return null;
            if(!string.IsNullOrEmpty(levelControlsId))manager.Unregister(levelControlsId);
            var activeLayout=Find<SparkLevelLayoutLoader>()?.ActiveLayout;
            if(!activeLayout)yield break;
            var canvas=activeLayout.GetComponentsInChildren<Canvas>(true)
                .FirstOrDefault(candidate=>candidate.name is "Board Foundry controls" or "Pulse Architect controls" or "Sensor Matrix controls" or "Voltage Guardian controls");
            if(!canvas)yield break;
            levelControlsId="active-level";
            RegisterCanvas(levelControlsId,"Current Level Controls",SparkUILayer.HUD,canvas.gameObject);
        }

        private void OnDestroy()
        {
            SparkEngineeringControlPanel.GestureVisualReady-=OnEngineeringVisual;
            SparkEngineeringDevicePanel.GestureVisualReady-=OnDeviceVisual;
            if(levels)levels.LevelStarted-=ScheduleLevelControls;
        }

        private void Native(string id,string label,SparkUILayer layer,Action<bool> apply,Func<bool> read,
            string group="workshop",bool blocks=false)
        {
            manager.RegisterNative(id,label,layer,group,blocks,apply,read);
        }

        private void BindExisting(string id,string label,SparkUILayer layer,Action<bool> apply,Func<bool> read)
        {
            var panel=manager.Find(id);
            if(panel)panel.BindNative(id,label,layer,"workshop",false,apply,read);
            else Native(id,label,layer,apply,read);
        }

        private void RegisterObject(string id,string label,SparkUILayer layer,GameObject root,string group="")
        {
            if(root)Native(id,label,layer,value=>{if(root)root.SetActive(value);},()=>root && root.activeInHierarchy,group);
        }

        private void RegisterCanvas(string id,string label,SparkUILayer layer,GameObject root,string group="")
        {
            if(!root || !root.TryGetComponent<Canvas>(out var canvas))return;
            Native(id,label,layer,value=>
            {
                if(!canvas)return;
                if(value && !root.activeSelf)root.SetActive(true);
                canvas.enabled=value;
                if(root.TryGetComponent<GraphicRaycaster>(out var raycaster))raycaster.enabled=value;
            },()=>canvas && canvas.isActiveAndEnabled,group);
        }

        private static void TopRight(GameObject root,float x,float y,float width)
        {
            if(!root || !root.TryGetComponent<RectTransform>(out var rect))return;
            var originalSize=rect.rect.size;
            if(originalSize.x<=0 || originalSize.y<=0)return;
            float scale=Mathf.Min(1f,width/originalSize.x);
            rect.anchorMin=rect.anchorMax=new Vector2(1,1);
            rect.pivot=new Vector2(1,1);
            rect.sizeDelta=originalSize;
            rect.localRotation=Quaternion.identity;
            rect.anchoredPosition3D=new Vector3(-x,-y,0f);
            rect.localScale=new Vector3(scale,scale,1);
        }

        private static void MaskMeterLaunchers(Transform meter)
        {
            foreach(var button in meter.GetComponentsInChildren<Button>(true))
            {
                if(button.transform.IsChildOf(meter.Find("MultimeterPanel")) ||
                   button.transform.IsChildOf(meter.Find("MultimeterSmallPanel")))continue;
                if(button.name.IndexOf("tab",StringComparison.OrdinalIgnoreCase)>=0)MaskLauncher(button.gameObject);
            }
        }

        private static void MaskLauncher(GameObject root)
        {
            if(!root)return;
            var group=root.GetComponent<CanvasGroup>();
            if(!group)group=root.AddComponent<CanvasGroup>();
            group.alpha=0;
            group.interactable=false;
            group.blocksRaycasts=false;
        }

        private static GameObject Child(Transform root,params string[] names)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item=>names.Contains(item.name))?.gameObject;
        }

        private static GameObject Node(string path)
        {
            string[] route=path.Split('/');
            var scene=SceneManager.GetActiveScene();
            var root=scene.GetRootGameObjects().FirstOrDefault(item=>item.name==route[0]);
            if(!root)return null;
            var current=root.transform;
            for(int i=1;i<route.Length && current;i++)current=current.Find(route[i]);
            return current?current.gameObject:null;
        }

        private static T Find<T>() where T:Component=>Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
    }
}


