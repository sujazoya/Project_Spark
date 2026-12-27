using System;
using UnityEngine;

namespace ProjectSpark.AdaptiveUI
{
    public enum SparkNativeGeometryMode { DirectRelative, NeutralCarrier }
    [Serializable]
    public sealed class SparkNativeWindowRoute
    {
        public string key,label,path,nativeId;
        public SparkNativeGeometryMode mode;
        public SparkNativeWindowRoute(string key,string label,string path,string nativeId="",SparkNativeGeometryMode mode=SparkNativeGeometryMode.DirectRelative)
        {this.key=key;this.label=label;this.path=path;this.nativeId=nativeId;this.mode=mode;}
    }
    public static class SparkNativeWindowRoutes
    {
        // Exact visual roots from MainMenu bindings, the Dec 20 hierarchy audit, and Dec 21 native creators.
        public static SparkNativeWindowRoute[] Defaults()=>new[]{
            new SparkNativeWindowRoute("wires","WIRE MANAGER","ProjectSpark Wire Manager UI/Wire Registry Panel","wires"),
            new SparkNativeWindowRoute("tutorial","TUTORIAL / OBJECTIVES","ProjectSparkUI/Main_HUD/TutorialHubRoot/Drawer","tutorial"),
            new SparkNativeWindowRoute("faults","FAULT INSPECTOR","SparkWorkbenchFaultInspectorCanvas/ExpandedPanel","faults"),
            new SparkNativeWindowRoute("shop-quick","SHOP QUICK ACCESS","ProjectSparkUI/Main_HUD/ShopQuickAccess","shop-quick"),
            new SparkNativeWindowRoute("whiteboard","TEACHING WHITEBOARD","SparkAIVisualTeachingCanvas/WhiteboardPanel","whiteboard"),
            new SparkNativeWindowRoute("telemetry","LIVE TELEMETRY","SparkAIVisualTeachingCanvas/LiveElectricalTelemetryCard","telemetry"),
            new SparkNativeWindowRoute("unified-tutorial","TUTORIAL HUB","SparkAIVisualTeachingCanvas/SparkAIUnifiedTutorialHubRoot/UnifiedTutorialHubCard"),
            new SparkNativeWindowRoute("voltage","VOLTAGE MONITOR","Spark_VoltageMonitor_Canvas/VoltageMonitor_Panel","voltage"),
            new SparkNativeWindowRoute("experiments","EXPERIMENT LAB","SparkCircuitExperimentLabCanvas/ExperimentWindow","experiments"),
            new SparkNativeWindowRoute("quick-ai","ASK SPARK","ProjectSpark_Gameplay/Spark AI/Canvas/AI Question Panel","quick-ai"),
            new SparkNativeWindowRoute("tools","WORKSHOP TOOLS","ProjectSparkUI/Main_HUD/HUD-Panel /Tools-Panel","tools"),
            new SparkNativeWindowRoute("view-tools","VIEW TOOLS","ProjectSparkUI/Main_HUD/HUD-Panel /HUD_ViewControls","view-tools"),
            new SparkNativeWindowRoute("three-tools","EXPANDED TOOLS","ProjectSparkUI/Main_HUD/HUD-Panel /SparkThreeModeTools","SparkThreeModeTools"),
            new SparkNativeWindowRoute("measurement","MEASUREMENT","ProjectSparkUI/Main_HUD/HUD-Panel /MeasurementHUD","measurement"),
            new SparkNativeWindowRoute("wire-controls","WIRE CONTROLS","ProjectSparkUI/Main_HUD/HUD-Panel /WireController"),
            new SparkNativeWindowRoute("engineering","AUTO DRAW","SparkEngineeringV14_Overlay/SafeArea/SparkEngineering_ControlPanel","",SparkNativeGeometryMode.NeutralCarrier),
            new SparkNativeWindowRoute("device-operator","DEVICE OPERATOR","SPARK_DeviceOperatorV16_Canvas/DeviceOperatorDrawer"),
            new SparkNativeWindowRoute("component-shop","COMPONENT SHOP","ProjectSparkShopPanel/Backdrop/ShopWindow","shop"),
            new SparkNativeWindowRoute("meter","VIRTUAL MULTIMETER","SparkVirtualMultimeterCanvas/MultimeterPanel","meter"),
            new SparkNativeWindowRoute("inventory","INVENTORY","ProjectSparkInventoryPanel/Backdrop/InventoryWindow","inventory"),
            new SparkNativeWindowRoute("learning","LEARNING LIBRARY","AILearningPanel/DetailedDrawer","learning"),
            new SparkNativeWindowRoute("guided-paths","GUIDED LEARNING","SparkAIVisualTeachingCanvas/SparkAIGuidedLearningPathsRoot/GuidedPathsCard"),
            new SparkNativeWindowRoute("learning-coach","LEARNING COACH","SparkAIVisualTeachingCanvas/SparkAILearningCoachRoot/LearningCoachCard")
        };
    }
}
